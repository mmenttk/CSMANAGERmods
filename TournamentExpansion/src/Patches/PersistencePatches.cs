using System;
using System.Collections.Generic;
using HarmonyLib;
using TournamentExpansion.Core;

namespace TournamentExpansion.Patches
{
    [HarmonyPatch]
    public static class PersistencePatches
    {
        [HarmonyPatch(typeof(FileHandler), nameof(FileHandler.LoadTournamentsFromDatabase))]
        [HarmonyPostfix]
        public static void LoadTournamentsFromDatabase_Postfix(string databaseName)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            ExtensionRegistry.LoadDatabaseConfig(databaseName, DataHandler.useWorkshopDatabase);
        }

        [HarmonyPatch(typeof(FileHandler), nameof(FileHandler.LoadTournamentsFromResources))]
        [HarmonyPostfix]
        public static void LoadTournamentsFromResources_Postfix()
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            // Only reset if we don't have a custom DB actively configured
            if (string.IsNullOrEmpty(DataHandler.customDataBaseToUse))
            {
                ExtensionRegistry.ResetDatabaseConfig();
            }
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.CreateNewGame))]
        [HarmonyPrefix]
        public static void CreateNewGame_Prefix(string pathToFile)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            ExtensionRegistry.IsCreatingNewGame = true;
            // Ensure DB config is loaded for the currently selected database
            if (!string.IsNullOrEmpty(DataHandler.customDataBaseToUse))
            {
                ExtensionRegistry.LoadDatabaseConfig(DataHandler.customDataBaseToUse, DataHandler.useWorkshopDatabase);
            }
            ExtensionRegistry.ResetStateForNewGame(DataHandler.customDataBaseToUse);
            Plugin.LogVerbose($"CreateNewGame started for '{pathToFile}'. Reset mod state.");
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.CreateNewGame))]
        [HarmonyPostfix]
        public static void CreateNewGame_Postfix(string pathToFile)
        {
            try
            {
                if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
                {
                    return;
                }
                if (DataHandler.tournamentStages?.tournamentStages != null)
                {
                    ExtensionRegistry.BindStageConfigs(DataHandler.tournamentStages.tournamentStages);
                }
                ExtensionRegistry.SaveState(pathToFile);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Error in CreateNewGame_Postfix: {ex}");
            }
            finally
            {
                ExtensionRegistry.IsCreatingNewGame = false;
            }
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.SaveGame))]
        [HarmonyPostfix]
        public static void SaveGame_Postfix(string filename)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            ExtensionRegistry.SaveState(filename);
        }

        [HarmonyPatch(typeof(DataHandler), nameof(DataHandler.LoadGame))]
        [HarmonyPrefix]
        public static void LoadGame_Prefix(string pathOfFile)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            // During CreateNewGame, CS Manager immediately calls LoadGame(pathToFile).
            // The fresh state is already prepared in CreateNewGame_Prefix.
            if (ExtensionRegistry.IsCreatingNewGame)
            {
                return;
            }
            ExtensionRegistry.LoadState(pathOfFile);
        }

        [HarmonyPatch(typeof(Tournament), nameof(Tournament.GenerateAndSetDates))]
        [HarmonyPostfix]
        public static void GenerateAndSetDates_Postfix(List<TournamentStage> tournamentStages)
        {
            if (Plugin.EnableMod != null && !Plugin.EnableMod.Value)
            {
                return;
            }
            if (tournamentStages != null)
            {
                ExtensionRegistry.BindStageConfigs(tournamentStages);
            }
        }
    }
}
