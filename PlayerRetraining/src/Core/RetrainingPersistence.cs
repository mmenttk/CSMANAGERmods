using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace PlayerRetraining.Core
{
    public static class RetrainingPersistence
    {
        public const string SaveFolderName = "PlayerRetrainingSaves";
        public const string SaveExtension = ".retrain.json";

        public static RetrainingSaveState State { get; private set; } = new RetrainingSaveState();
        public static bool IsCreatingNewGame { get; internal set; }

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore
        };

        public static string GetSaveSidecarPath(string saveNameOrPath)
        {
            string saveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? "");
            if (string.IsNullOrEmpty(saveName)) return null;
            return Path.Combine(Application.persistentDataPath, SaveFolderName, saveName + SaveExtension);
        }

        public static void ResetForNewGame(string saveNameOrPath)
        {
            State = new RetrainingSaveState
            {
                Version = 1,
                SaveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? ""),
                ActiveAssignments = new List<RetrainingAssignment>()
            };
        }

        public static void LoadState(string saveNameOrPath)
        {
            string saveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? "");
            try
            {
                string path = GetSaveSidecarPath(saveNameOrPath);
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    var loaded = JsonConvert.DeserializeObject<RetrainingSaveState>(File.ReadAllText(path));
                    if (loaded != null)
                    {
                        loaded.ActiveAssignments ??= new List<RetrainingAssignment>();
                        State = loaded;
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed loading retraining sidecar for '{saveNameOrPath}': {ex}");
            }

            State = new RetrainingSaveState { Version = 1, SaveName = saveName };
        }

        public static void SaveState(string saveNameOrPath)
        {
            try
            {
                string target = GetSaveSidecarPath(saveNameOrPath);
                if (string.IsNullOrEmpty(target)) return;

                State.SaveName = Path.GetFileNameWithoutExtension(saveNameOrPath ?? "");
                string dir = Path.GetDirectoryName(target);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string tmp = target + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(State, JsonSettings));
                if (File.Exists(target)) File.Delete(target);
                File.Move(tmp, target);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed saving retraining sidecar for '{saveNameOrPath}': {ex}");
            }
        }

        public static RetrainingAssignment GetAssignment(int playerId)
        {
            return State?.ActiveAssignments?.Find(a => a != null && a.PlayerId == playerId);
        }

        public static void SetAssignment(RetrainingAssignment assignment)
        {
            if (assignment == null) return;
            State ??= new RetrainingSaveState();
            State.ActiveAssignments ??= new List<RetrainingAssignment>();
            State.ActiveAssignments.RemoveAll(a => a != null && a.PlayerId == assignment.PlayerId);
            State.ActiveAssignments.Add(assignment);
        }

        public static void RemoveAssignment(int playerId)
        {
            State?.ActiveAssignments?.RemoveAll(a => a != null && a.PlayerId == playerId);
        }
    }
}
