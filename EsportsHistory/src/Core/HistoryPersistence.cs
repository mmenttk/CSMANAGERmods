using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace EsportsHistory.Core
{
    public static class HistoryPersistence
    {
        public const string SaveFolderName = "EsportsHistorySaves";
        public const string SaveExtension = ".history.json";

        public static HistorySaveState State { get; private set; } = new HistorySaveState();
        public static bool IsCreatingNewGame { get; internal set; }
        public static string ActiveSaveName { get; private set; } = "";

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore
        };

        public static string GetSaveSidecarPath(string saveNameOrPath)
        {
            string saveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? "");
            if (string.IsNullOrEmpty(saveName))
            {
                return null;
            }
            return Path.Combine(Application.persistentDataPath, SaveFolderName, saveName + SaveExtension);
        }

        public static void ResetForNewGame(string saveNameOrPath)
        {
            ActiveSaveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? "");
            State = new HistorySaveState
            {
                Version = 1,
                SaveName = ActiveSaveName
            };
        }

        public static void LoadState(string saveNameOrPath)
        {
            ActiveSaveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? "");
            try
            {
                string path = GetSaveSidecarPath(saveNameOrPath);
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var loaded = JsonConvert.DeserializeObject<HistorySaveState>(json);
                    if (loaded != null)
                    {
                        if (loaded.RetiredLegends == null)
                        {
                            loaded.RetiredLegends = new System.Collections.Generic.List<PlayerHistoryEntry>();
                        }
                        foreach (var entry in loaded.RetiredLegends)
                        {
                            HistoryLogic.ComputeHallOfFameScore(entry);
                        }
                        State = loaded;
                        Plugin.LogVerbose($"Loaded EsportsHistory sidecar '{path}' ({loaded.RetiredLegends.Count} retired legends).");
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed to load EsportsHistory sidecar for '{saveNameOrPath}': {ex}");
            }

            State = new HistorySaveState
            {
                Version = 1,
                SaveName = ActiveSaveName
            };
        }

        public static void SaveState(string saveNameOrPath)
        {
            try
            {
                string targetPath = GetSaveSidecarPath(saveNameOrPath);
                if (string.IsNullOrEmpty(targetPath))
                {
                    return;
                }

                ActiveSaveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? "");
                State.SaveName = ActiveSaveName;

                string dir = Path.GetDirectoryName(targetPath);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tmpPath = targetPath + ".tmp";
                string json = JsonConvert.SerializeObject(State, JsonSettings);
                File.WriteAllText(tmpPath, json);
                if (File.Exists(targetPath))
                {
                    File.Delete(targetPath);
                }
                File.Move(tmpPath, targetPath);

                Plugin.LogVerbose($"Saved EsportsHistory sidecar '{targetPath}' ({State.RetiredLegends.Count} retired legends).");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed to save EsportsHistory sidecar for '{saveNameOrPath}': {ex}");
            }
        }

        public static void UpsertRetiredLegend(PlayerHistoryEntry entry)
        {
            if (entry == null)
            {
                return;
            }
            entry.IsRetired = true;
            HistoryLogic.ComputeHallOfFameScore(entry);

            if (State == null)
            {
                State = new HistorySaveState();
            }
            if (State.RetiredLegends == null)
            {
                State.RetiredLegends = new System.Collections.Generic.List<PlayerHistoryEntry>();
            }

            int idx = State.RetiredLegends.FindIndex(x => x != null && x.PlayerId == entry.PlayerId && entry.PlayerId > 0);
            if (idx >= 0)
            {
                State.RetiredLegends[idx] = entry;
            }
            else
            {
                State.RetiredLegends.Add(entry);
            }

            Plugin.LogVerbose($"Archived retired player '{entry.Name}' (id={entry.PlayerId}, maps={entry.CareerMaps}, hof={entry.HallOfFameScore:F1}).");
        }
    }
}
