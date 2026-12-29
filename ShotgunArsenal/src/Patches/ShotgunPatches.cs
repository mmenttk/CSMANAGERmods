using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ShotgunArsenal.Core;
using UnityEngine;

namespace ShotgunArsenal.Patches
{
    [HarmonyPatch]
    public static class ShotgunPatches
    {
        private static readonly MethodInfo LoadTextureMethod =
            AccessTools.Method(typeof(DataHandler), "LoadTexture", new[] { typeof(string) });

        [ThreadStatic]
        private static bool _currentBuyerIsAnchor;

        [ThreadStatic]
        private static int _currentBuyMapId;

        [ThreadStatic]
        private static bool _inShotgunWeaponFilter;

        [ThreadStatic]
        private static float _lastCheckDistance;

        [ThreadStatic]
        private static int _lastCheckShotgunId;

        private static bool _loggedRegistration;

        private static bool UsePelletPhysics =>
            Plugin.EnableCloseRangePelletPhysics == null || Plugin.EnableCloseRangePelletPhysics.Value;

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.LoadWeaponsFiles))]
        [HarmonyPostfix]
        public static void LoadWeaponsFiles_Postfix()
        {
            EnsureShotgunAssetsLoaded();
            EnsureShotgunsInWeaponList(DataHandler.weapons?.weapons);
        }

        [HarmonyPatch(typeof(FileHandler), nameof(FileHandler.LoadWeaponsFromResources))]
        [HarmonyPostfix]
        public static void LoadWeaponsFromResources_Postfix(Weapons __result)
        {
            if (__result?.weapons == null) return;
            EnsureShotgunsInWeaponList(__result.weapons);
        }

        [HarmonyPatch(typeof(DashboardManager), "Start")]
        [HarmonyPostfix]
        public static void DashboardManager_Start_Postfix()
        {
            EnsureShotgunAssetsLoaded();
            EnsureShotgunsInWeaponList(DataHandler.weapons?.weapons);
        }

        [HarmonyPatch(typeof(MatchEngineManager), "InitializeMatch")]
        [HarmonyPrefix]
        public static void MatchEngineManager_InitializeMatch_Prefix()
        {
            EnsureShotgunAssetsLoaded();
            EnsureShotgunsInWeaponList(DataHandler.weapons?.weapons);
        }

        [HarmonyPatch(typeof(MatchEngineManager), "InitializeMatch")]
        [HarmonyPostfix]
        public static void MatchEngineManager_InitializeMatch_Postfix()
        {
            EnsureDroppedWeaponIcons();
        }

        [HarmonyPatch(typeof(MatchEngineManager), "Start")]
        [HarmonyPrefix]
        public static void MatchEngineManager_Start_Prefix()
        {
            EnsureShotgunAssetsLoaded();
            EnsureShotgunsInWeaponList(DataHandler.weapons?.weapons);
        }

        private static Texture2D CreateFallbackWhiteTexture(string name)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, 255);
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            tex.name = name;
            return tex;
        }

        private static void EnsureDroppedWeaponIcons()
        {
            try
            {
                var dropped = MatchEngineUtil.droppedWeaponObjects;
                if (dropped == null || dropped.Count == 0)
                {
                    return;
                }

                foreach (var obj in dropped)
                {
                    if (obj == null)
                    {
                        continue;
                    }

                    Transform parent = obj.transform;
                    Transform template = null;
                    for (int i = 0; i < parent.childCount; i++)
                    {
                        var child = parent.GetChild(i);
                        if (child != null && child.GetComponent<SpriteRenderer>() != null)
                        {
                            template = child;
                            break;
                        }
                    }

                    foreach (var spec in ShotgunLogic.GetAllSpecs())
                    {
                        string childName = "WeaponIcon" + spec.Id;
                        if (parent.Find(childName) != null)
                        {
                            continue;
                        }

                        GameObject iconObj;
                        if (template != null)
                        {
                            iconObj = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
                            iconObj.name = childName;
                        }
                        else
                        {
                            iconObj = new GameObject(childName);
                            iconObj.transform.SetParent(parent, false);
                            iconObj.AddComponent<SpriteRenderer>();
                        }

                        iconObj.transform.localPosition = Vector3.zero;
                        iconObj.transform.localScale = new Vector3(0.56f, 0.56f, 1f);
                        iconObj.SetActive(false);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[Shotguns] Failed ensuring dropped weapon icons: {ex.Message}");
            }
        }

        public static void EnsureShotgunAssetsLoaded()
        {
            try
            {
                string assetsDir = Plugin.AssetsDir;
                string customIconsDir = Path.Combine(Application.persistentDataPath, "CustomWeaponIcons");
                string customSoundsDir = Path.Combine(Application.persistentDataPath, "CustomWeaponSounds");

                DataHandler.weaponWhiteIcons ??= new List<Texture2D>();
                DataHandler.weaponSkins ??= new List<Texture2D>();
                DataHandler.weaponSkinsDictionary ??= new Dictionary<int, List<Sprite>>();
                DataHandler.weaponSounds ??= new List<AudioClip>();

                foreach (var spec in ShotgunLogic.GetAllSpecs())
                {
                    // 1. Resolve icon texture (existing -> override -> bundled -> 4x4 fallback so Sprite.Create never gets null)
                    Texture2D tex = DataHandler.weaponWhiteIcons.Find(t => t != null && t.name == spec.IconName);
                    if (tex == null)
                    {
                        string overrideIcon = Path.Combine(customIconsDir, spec.IconName + ".png");
                        string bundledIcon = Path.Combine(assetsDir, spec.IconName + ".png");
                        string iconPath = File.Exists(overrideIcon) ? overrideIcon : (File.Exists(bundledIcon) ? bundledIcon : null);

                        if (iconPath != null && LoadTextureMethod != null)
                        {
                            tex = LoadTextureMethod.Invoke(null, new object[] { iconPath }) as Texture2D;
                            if (tex != null)
                            {
                                tex.name = spec.IconName;
                                Plugin.LogVerbose($"[Shotguns] Loaded icon '{spec.IconName}' from {iconPath}");
                            }
                        }
                        else
                        {
                            Plugin.Log?.LogWarning($"[Shotguns] Missing icon PNG for {spec.Name} ({bundledIcon}); using fallback texture.");
                        }

                        if (tex == null)
                        {
                            tex = CreateFallbackWhiteTexture(spec.IconName);
                        }
                    }

                    // 2. Ensure white icon list entry
                    if (!DataHandler.weaponWhiteIcons.Any(t => t != null && t.name == spec.IconName))
                    {
                        DataHandler.weaponWhiteIcons.Add(tex);
                    }

                    // 3. Ensure weaponSkins entry (used by MatchEngineManager.InitializeMatch)
                    Texture2D skinTex = DataHandler.weaponSkins.Find(t => t != null && t.name == spec.IconName);
                    if (skinTex == null)
                    {
                        skinTex = tex;
                        skinTex.name = spec.IconName;
                        DataHandler.weaponSkins.Add(skinTex);
                    }

                    // 4. Ensure weaponSkinsDictionary[spec.Id] has 5 non-null Sprites (Random.Range(1, 6) in PrepareMatchEnginePlayer)
                    if (!DataHandler.weaponSkinsDictionary.TryGetValue(spec.Id, out var sprites)
                        || sprites == null
                        || sprites.Count < 5
                        || sprites.Any(s => s == null))
                    {
                        var spriteList = new List<Sprite>(5);
                        var rect = new Rect(0f, 0f, skinTex.width, skinTex.height);
                        var pivot = new Vector2(0.5f, 0.5f);
                        for (int i = 0; i < 5; i++)
                        {
                            spriteList.Add(Sprite.Create(skinTex, rect, pivot));
                        }
                        DataHandler.weaponSkinsDictionary[spec.Id] = spriteList;
                    }

                    // 5. Sound (user override in CustomWeaponSounds wins, else bundled WAV, else fallback to revolver)
                    if (!DataHandler.weaponSounds.Any(a => a != null && a.name == spec.SoundKey))
                    {
                        string overrideWav = Path.Combine(customSoundsDir, spec.SoundKey + ".wav");
                        string bundledWav = Path.Combine(assetsDir, spec.SoundKey + ".wav");
                        string wavPath = File.Exists(overrideWav) ? overrideWav : (File.Exists(bundledWav) ? bundledWav : null);

                        if (wavPath != null)
                        {
                            var clip = WavUtility.ToAudioClip(wavPath);
                            if (clip != null)
                            {
                                clip.name = spec.SoundKey;
                                DataHandler.weaponSounds.Add(clip);
                                Plugin.LogVerbose($"[Shotguns] Loaded sound '{spec.SoundKey}' from {wavPath}");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Shotguns] Failed loading shotgun assets: {ex}");
            }
        }

        public static void EnsureShotgunsInWeaponList(List<Weapon> list)
        {
            if (list == null)
            {
                return;
            }

            string fallbackSound = DataHandler.weaponSounds != null && DataHandler.weaponSounds.Any(a => a != null && a.name == "cs2_revolver_fire")
                ? "cs2_revolver_fire"
                : string.Empty;

            int added = 0;
            int synced = 0;
            foreach (var spec in ShotgunLogic.GetAllSpecs())
            {
                string soundKey = DataHandler.weaponSounds != null && DataHandler.weaponSounds.Any(a => a != null && a.name == spec.SoundKey)
                    ? spec.SoundKey
                    : (File.Exists(Path.Combine(Plugin.AssetsDir, spec.SoundKey + ".wav")) ? spec.SoundKey : fallbackSound);

                var existing = list.Find(w => w != null && w.id == spec.Id);
                if (existing != null)
                {
                    existing.type = Weapon.Type.smg;
                    existing.availability = (Weapon.Availability)spec.Availability;
                    existing.price = spec.Price;
                    existing.tier = spec.Tier;
                    existing.killReward = spec.KillReward;
                    existing.damage = spec.BaseDamage;
                    existing.armorMultiplier = spec.ArmorMultiplier;
                    existing.hsMultiplier = spec.HsMultiplier;
                    existing.accuracy = spec.Accuracy;
                    existing.movingAccuracyPenalty = spec.MovingAccuracyPenalty;
                    existing.recoilIncreasePerShot = spec.RecoilIncreasePerShot;
                    existing.recoilResetTime = spec.RecoilResetTime;
                    existing.shotInterval = spec.ShotInterval;
                    existing.damageDropOffPerUnitOfDistance = spec.DamageDropoffPerUnit;
                    existing.ammo = spec.Ammo;
                    existing.reloadTime = spec.ReloadTime;
                    existing.customName = spec.Name;
                    existing.iconName = spec.IconName;
                    existing.weaponSoundKey = soundKey;
                    if (existing.skinNames == null || existing.skinNames.Count < 5 || existing.skinNames.Any(string.IsNullOrEmpty))
                    {
                        existing.skinNames = new List<string>
                        {
                            spec.IconName,
                            spec.IconName,
                            spec.IconName,
                            spec.IconName,
                            spec.IconName
                        };
                    }
                    synced++;
                    continue;
                }

                list.Add(new Weapon
                {
                    id = spec.Id,
                    type = Weapon.Type.smg, // Save-safe vanilla enum value; GetNameOfType patched to return "Shotgun"
                    availability = (Weapon.Availability)spec.Availability,
                    price = spec.Price,
                    tier = spec.Tier,
                    killReward = spec.KillReward,
                    damage = spec.BaseDamage,
                    armorMultiplier = spec.ArmorMultiplier,
                    hsMultiplier = spec.HsMultiplier,
                    accuracy = spec.Accuracy,
                    movingAccuracyPenalty = spec.MovingAccuracyPenalty,
                    recoilIncreasePerShot = spec.RecoilIncreasePerShot,
                    recoilResetTime = spec.RecoilResetTime,
                    shotInterval = spec.ShotInterval,
                    damageDropOffPerUnitOfDistance = spec.DamageDropoffPerUnit,
                    ammo = spec.Ammo,
                    reloadTime = spec.ReloadTime,
                    customName = spec.Name,
                    iconName = spec.IconName,
                    weaponSoundKey = soundKey,
                    iconBackgroundSizeX = 100,
                    iconBackgroundSizeY = 400,
                    matchEngineScaleX = 0.56f,
                    matchEngineScaleY = 0.56f,
                    skinNames = new List<string>
                    {
                        spec.IconName,
                        spec.IconName,
                        spec.IconName,
                        spec.IconName,
                        spec.IconName
                    }
                });
                added++;
            }

            if (added > 0 && !_loggedRegistration)
            {
                _loggedRegistration = true;
                Plugin.Log?.LogInfo($"[Shotguns] Registered {added} shotgun(s) (XM1014, MAG-7, Nova, Sawed-Off).");
            }
            if (synced > 0)
            {
                Plugin.LogVerbose($"[Shotguns] Synced stats for {synced} existing shotgun(s).");
            }
        }

        [HarmonyPatch(typeof(Weapon), nameof(Weapon.IsAvailableToBuy))]
        [HarmonyPostfix]
        public static void IsAvailableToBuy_Postfix(Weapon __instance, ref bool __result)
        {
            if (!Plugin.IsActive && __instance != null && ShotgunLogic.IsShotgun(__instance.id))
            {
                __result = false;
            }
        }

        [HarmonyPatch(typeof(Weapon), nameof(Weapon.GetNameOfType))]
        [HarmonyPostfix]
        public static void GetNameOfType_Postfix(Weapon __instance, ref string __result)
        {
            if (__instance == null) return;
            if (ShotgunLogic.IsShotgun(__instance.id))
            {
                __result = "Shotgun";
            }
        }

        [HarmonyPatch(typeof(Weapon), nameof(Weapon.CalculateDamage))]
        [HarmonyPrefix]
        public static bool CalculateDamage_Prefix(
            Weapon __instance,
            BaseMatchPlayer.BulletHit bulletHit,
            bool kevlar,
            bool helmet,
            float distance,
            ref int __result)
        {
            if (!UsePelletPhysics || __instance == null || !ShotgunLogic.IsShotgun(__instance.id))
            {
                return true;
            }

            float effDistance = MatchEngineUtil.matchEngineMap == null
                ? distance * ShotgunLogic.ComputeQuickSimShotgunDistanceScale()
                : distance;

            __result = ShotgunLogic.ComputeShotgunDamage(
                __instance.id,
                bulletHit == BaseMatchPlayer.BulletHit.headshot,
                kevlar,
                helmet,
                effDistance);
            return false;
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.CheckIfBulletHits))]
        [HarmonyPrefix]
        public static void CheckIfBulletHits_Prefix(BaseMatchPlayer __instance, ref float distanceToTarget)
        {
            _lastCheckShotgunId = 0;
            _lastCheckDistance = distanceToTarget;

            if (!UsePelletPhysics || __instance == null)
            {
                return;
            }

            var w = __instance.GetBestWeaponCarried();
            if (w == null || !ShotgunLogic.IsShotgun(w.id))
            {
                return;
            }

            float origDist = distanceToTarget;
            if (MatchEngineUtil.matchEngineMap == null)
            {
                // Quick Sim: gentler distance scale for hit check to avoid double-compressing with other SMG scalers
                distanceToTarget *= ShotgunLogic.ComputeQuickSimShotgunHitDistanceScale();
                _lastCheckDistance = origDist * ShotgunLogic.ComputeQuickSimShotgunDistanceScale();
            }
            else
            {
                _lastCheckDistance = origDist;
            }

            _lastCheckShotgunId = w.id;
        }

        [HarmonyPatch(typeof(BaseMatchPlayer), nameof(BaseMatchPlayer.CheckIfBulletHits))]
        [HarmonyPostfix]
        public static void CheckIfBulletHits_Postfix(ref (BaseMatchPlayer.BulletHit BulletHit, float HitChance) __result)
        {
            if (_lastCheckShotgunId == 0)
            {
                return;
            }

            int shotgunId = _lastCheckShotgunId;
            float dist = _lastCheckDistance;
            _lastCheckShotgunId = 0;

            float mult = ShotgunLogic.ComputeShotgunHitChanceMultiplier(shotgunId, dist);
            float adjusted = Mathf.Clamp(__result.HitChance * mult, 0.02f, 0.92f);

            if (Math.Abs(adjusted - __result.HitChance) < 0.001f)
            {
                return;
            }

            BaseMatchPlayer.BulletHit hit = __result.BulletHit;
            if (hit == BaseMatchPlayer.BulletHit.miss && adjusted > __result.HitChance)
            {
                // Close-range pellet spread converts some near-misses into body/head hits
                float convertProb = (adjusted - __result.HitChance) / Math.Max(0.01f, 1f - __result.HitChance);
                if (UnityEngine.Random.value <= convertProb)
                {
                    hit = UnityEngine.Random.value <= 0.25f
                        ? BaseMatchPlayer.BulletHit.headshot
                        : BaseMatchPlayer.BulletHit.body;
                }
            }
            else if (hit != BaseMatchPlayer.BulletHit.miss && adjusted < __result.HitChance)
            {
                // Long-range pellet spread drops some hits down to misses
                float keepProb = adjusted / Math.Max(0.01f, __result.HitChance);
                if (UnityEngine.Random.value > keepProb)
                {
                    hit = BaseMatchPlayer.BulletHit.miss;
                }
            }

            __result = (hit, adjusted);
        }

        [HarmonyPatch(typeof(MatchPurchaseFunctions), nameof(MatchPurchaseFunctions.PurchaseForPlayer))]
        [HarmonyPrefix]
        public static void PurchaseForPlayer_TrackContext_Prefix(BaseMatchTeam team, BaseMatchPlayer player, bool isAttacking)
        {
            _currentBuyerIsAnchor = false;
            _currentBuyMapId = MatchUtil.activeMatchMap?.mapId ?? 0;

            if (!Plugin.IsActive || team == null || player == null || isAttacking)
            {
                return;
            }

            _currentBuyerIsAnchor = IsDefenseCloseAnchor(team, player, _currentBuyMapId);
        }

        [HarmonyPatch(typeof(MatchPurchaseFunctions), nameof(MatchPurchaseFunctions.PurchaseForPlayer))]
        [HarmonyFinalizer]
        public static Exception PurchaseForPlayer_TrackContext_Finalizer(Exception __exception)
        {
            _currentBuyerIsAnchor = false;
            _currentBuyMapId = 0;
            return __exception;
        }

        [HarmonyPatch(typeof(BaseMatchTeam), nameof(BaseMatchTeam.DistributeWeapons))]
        [HarmonyPrefix]
        public static bool DistributeWeapons_UpgradeShotguns_Prefix(BaseMatchTeam __instance)
        {
            if (__instance?.players == null || __instance.purchaseStrategy != BaseMatchTeam.PurchaseStrategy.full)
            {
                return true;
            }

            int mapId = MatchUtil.activeMatchMap?.mapId ?? 0;
            bool isCloseMap = mapId == 1 || mapId == 3 || mapId == 4 || mapId == 7 || mapId == 8;

            foreach (BaseMatchPlayer player in __instance.players)
            {
                if (player == null || player.IsDead() || player.primaryWeapon == null)
                {
                    continue;
                }

                if (!ShotgunLogic.IsShotgun(player.primaryWeapon.id))
                {
                    continue;
                }

                bool isCloseAnchorOnCloseMap = !__instance.isAttacking
                    && isCloseMap
                    && IsDefenseCloseAnchor(__instance, player, mapId);

                if (!Plugin.IsActive || ShotgunLogic.ShouldUpgradeCarriedShotgun(
                    isFullBuy: true,
                    weaponId: player.primaryWeapon.id,
                    playerMoney: player.money,
                    isAttacking: __instance.isAttacking,
                    isCloseAnchorOnCloseMap: isCloseAnchorOnCloseMap))
                {
                    player.primaryWeapon = null;
                }
            }

            return true;
        }

        private static bool IsDefenseCloseAnchor(BaseMatchTeam team, BaseMatchPlayer player, int mapId)
        {
            try
            {
                var tactic = team.GetActiveMapTactic(mapId);
                var pos = tactic?.GetPlayerRoleBySide(player.id, isDefending: true);
                return pos != null &&
                    (pos.positionType == MapPosition.PositionType.aAnchor ||
                     pos.positionType == MapPosition.PositionType.bAnchor);
            }
            catch
            {
                return false;
            }
        }

        [HarmonyPatch(typeof(WeaponFunctions), nameof(WeaponFunctions.GetBestWeaponAffordable))]
        [HarmonyPrefix]
        public static bool GetBestWeaponAffordable_Prefix(
            bool isAttacking,
            bool wantsSniper,
            int budget,
            ref Weapon __result)
        {
            if (_inShotgunWeaponFilter || DataHandler.weapons?.weapons == null)
            {
                return true;
            }

            EnsureShotgunsInWeaponList(DataHandler.weapons.weapons);

            int selectedShotgunId = 0;
            if (Plugin.IsActive)
            {
                float buyMult = Plugin.BuyFrequencyMultiplier?.Value ?? 1.0f;
                selectedShotgunId = ShotgunLogic.SelectShotgunIdForBuy(
                    isAttacking,
                    wantsSniper,
                    budget,
                    _currentBuyMapId,
                    _currentBuyerIsAnchor,
                    buyMult,
                    UnityEngine.Random.value,
                    UnityEngine.Random.value);
            }

            if (selectedShotgunId != 0)
            {
                var sg = DataHandler.weapons.weapons.Find(w => w != null && w.id == selectedShotgunId);
                if (sg != null && sg.price <= budget)
                {
                    Plugin.LogVerbose($"[Shotguns] Bought {sg.GetName()} (${sg.price}, budget=${budget}, map={_currentBuyMapId}, anchor={_currentBuyerIsAnchor}).");
                    __result = sg;
                    return false;
                }
            }

            // Exclude shotguns from vanilla uniform tier roll so Tier 3/4 rounds don't spam 4 shotguns (or buy them when disabled)
            var removed = DataHandler.weapons.weapons.FindAll(w => w != null && ShotgunLogic.IsShotgun(w.id));
            if (removed.Count == 0)
            {
                return true;
            }

            _inShotgunWeaponFilter = true;
            try
            {
                DataHandler.weapons.weapons.RemoveAll(w => w != null && ShotgunLogic.IsShotgun(w.id));
                __result = WeaponFunctions.GetBestWeaponAffordable(isAttacking, wantsSniper, budget);
            }
            finally
            {
                DataHandler.weapons.weapons.AddRange(removed);
                _inShotgunWeaponFilter = false;
            }

            return false;
        }
    }
}
