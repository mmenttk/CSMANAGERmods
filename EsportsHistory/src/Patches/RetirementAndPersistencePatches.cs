using System;
using System.Collections.Generic;
using EsportsHistory.Core;
using HarmonyLib;

namespace EsportsHistory.Patches
{
    [HarmonyPatch]
    public static class RetirementAndPersistencePatches
    {
        [ThreadStatic]
        private static Random _rng;

        private static Random GetRng()
        {
            if (_rng == null)
            {
                _rng = new Random(unchecked(Environment.TickCount * 397 ^ System.Threading.Thread.CurrentThread.ManagedThreadId));
            }
            return _rng;
        }

        [HarmonyPatch(typeof(RegenFunctions), nameof(RegenFunctions.RetirePlayer))]
        [HarmonyPrefix]
        public static void RetirePlayer_Prefix(Player player)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
                if (player == null) return;

                var entry = HistorySnapshotBuilder.BuildPlayerEntry(player, isRetired: true);
                bool becameStaff = TryConvertPlayerToStaff(player, entry);

                bool archiveEnabled = Plugin.ArchiveRetiredPlayers == null || Plugin.ArchiveRetiredPlayers.Value;
                if (archiveEnabled)
                {
                    int minMaps = Plugin.MinMapsToArchive?.Value ?? 10;
                    if (becameStaff || HistoryLogic.ShouldArchiveRetiredPlayer(entry, minMaps))
                    {
                        HistoryPersistence.UpsertRetiredLegend(entry);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"EsportsHistory RetirePlayer_Prefix error: {ex}");
            }
        }

        private static bool TryConvertPlayerToStaff(Player player, PlayerHistoryEntry entry)
        {
            if (Plugin.EnableRetiredPlayersToStaff == null || !Plugin.EnableRetiredPlayersToStaff.Value)
            {
                return false;
            }
            if (player.temporaryStandIn || player.academyPlayer || player.age < 23)
            {
                return false;
            }
            if (DataHandler.staffers?.staffers == null || DataHandler.staffLookup == null)
            {
                return false;
            }
            if (string.IsNullOrWhiteSpace(player.name) || DataHandler.FindStaffByName(player.name) != null)
            {
                return false;
            }

            var profile = new PlayerRetirementProfile
            {
                Name = player.name,
                Age = player.age,
                Reputation = player.reputation,
                CareerMaps = entry?.CareerMaps ?? 0,
                MajorsWon = entry?.MajorsWon ?? 0,
                TotalTrophies = entry?.TotalTrophies ?? 0,
                HallOfFameScore = entry?.HallOfFameScore ?? 0f,
                IsPrimaryIgl = player.personality != null && player.personality.WantsIglRole(PlayerContract.RoleStatus.primary),
                IsSecondaryIgl = player.personality != null && player.personality.WantsIglRole(PlayerContract.RoleStatus.secondary),
                Leadership = player.skills?.leadership ?? 10f,
                Overview = player.skills?.overview ?? 10f,
                Decisions = player.skills?.decisions ?? 10f,
                Composure = player.skills?.composure ?? 10f,
                Teamwork = player.skills?.teamwork ?? 10f,
                Utility = player.skills?.utility ?? 10f,
                Consistency = player.skills?.consistency ?? 10f,
                QuietPassion = player.personality?.quietPassion ?? 50f,
                KindMean = player.personality?.kindMean ?? 50f,
                ContentAmbition = player.personality?.contentAmbition ?? 50f
            };

            float mult = Plugin.ConversionChanceMultiplier?.Value ?? 1.0f;
            int minMaps = Plugin.MinCareerMapsForStaff?.Value ?? 15;
            var plan = PlayerToStaffLogic.BuildConversionPlan(profile, GetRng(), mult, minMaps);
            if (!plan.ShouldConvert)
            {
                return false;
            }

            var staff = new Staff();
            staff.id = DataHandler.FindIdForStaff();
            staff.name = player.name;
            staff.age = player.age;
            staff.nation = player.nation;
            staff.reputation = plan.StaffReputation;
            staff.retirementConsiderationAge = plan.RetirementConsiderationAge;
            staff.portrait = player.portrait ?? new Portrait();
            staff.preferredMentality = player.preferredMentality;
            staff.languagesSpoken = player.languagesSpoken != null
                ? new List<LanguageSpoken>(player.languagesSpoken)
                : (DataHandler.FindNationById(player.nation)?.GenerateLanguagesSpoken() ?? new List<LanguageSpoken>());
            staff.playerAwards = player.playerAwards != null
                ? new List<PlayerAward>(player.playerAwards)
                : new List<PlayerAward>();

            staff.skills = new StaffSkills();
            staff.skills.SetSkillByType(StaffSkills.StaffSkillTypes.tactical, plan.Tactical);
            staff.skills.SetSkillByType(StaffSkills.StaffSkillTypes.mental, plan.Mental);
            staff.skills.SetSkillByType(StaffSkills.StaffSkillTypes.youngsters, plan.Youngsters);
            staff.skills.SetSkillByType(StaffSkills.StaffSkillTypes.discipline, plan.Discipline);
            staff.skills.SetSkillByType(StaffSkills.StaffSkillTypes.motivation, plan.Motivation);
            staff.skills.SetSkillByType(StaffSkills.StaffSkillTypes.judgingAbility, plan.JudgingAbility);
            staff.skills.SetSkillByType(StaffSkills.StaffSkillTypes.judgingPotential, plan.JudgingPotential);

            staff.SetPotential(Person.PotentialType.staff, null, plan.TotalStaffPotential, null, staff.skills);

            staff.careerInterests = new List<CareerInterest>();
            for (int i = 0; i <= 5; i++)
            {
                staff.careerInterests.Add(new CareerInterest
                {
                    roleType = (StaffContract.StaffRole)i,
                    roleInterest = plan.RoleInterests[i]
                });
            }

            staff.SetMonthsSinceNewContract(6);

            DataHandler.staffers.staffers.Add(staff);
            DataHandler.staffLookup[staff.id] = staff;

            string roleLabel = PlayerToStaffLogic.FormatRoleShort(plan.PreferredRole);
            if (entry != null)
            {
                entry.BecameStaff = true;
                entry.StaffId = staff.id;
                entry.StaffRoleLabel = roleLabel;
            }

            Plugin.Log?.LogInfo(
                $"Retired player '{player.name}' (age {player.age}) transitioned to staff as {roleLabel} " +
                $"(staffId={staff.id}, pot={plan.TotalStaffPotential}, rep={staff.reputation}).");
            return true;
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.CreateNewGame))]
        [HarmonyPrefix]
        public static void CreateNewGame_Prefix(string pathToFile)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
            HistoryPersistence.IsCreatingNewGame = true;
            HistoryPersistence.ResetForNewGame(pathToFile);
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.CreateNewGame))]
        [HarmonyPostfix]
        public static void CreateNewGame_Postfix(string pathToFile)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
                HistoryPersistence.SaveState(pathToFile);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"EsportsHistory CreateNewGame_Postfix error: {ex}");
            }
            finally
            {
                HistoryPersistence.IsCreatingNewGame = false;
            }
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.SaveGame))]
        [HarmonyPostfix]
        public static void SaveGame_Postfix(string filename)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
            HistoryPersistence.SaveState(filename);
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.LoadGame))]
        [HarmonyPrefix]
        public static void LoadGame_Prefix(string pathOfFile)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value) return;
            if (HistoryPersistence.IsCreatingNewGame) return;
            HistoryPersistence.LoadState(pathOfFile);
        }
    }
}
