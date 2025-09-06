using MelonLoader;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.IO;
using MelonLoader.Utils;
using UnityEngine;
using HarmonyLib;
using ScheduleOne;
using ScheduleOne.ItemFramework;
using ScheduleOne.PlayerScripts;
using ScheduleOne.UI.Shop;
using ScheduleOne.EntityFramework;
using FurnitureMod.Common;
using FurnitureMod.Assets;
using FurnitureMod.Runtime;
using FurnitureMod.Injection;
using Object = UnityEngine.Object;

[assembly: MelonInfo(typeof(FurnitureMod.Core), "FurnitureMod", "1.0.0", "Bars")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace FurnitureMod
{
    public class Core : MelonMod
    {
        private AssetBundle loadedBundle;
        private GameObject prefabInstance;

        private static HarmonyLib.Harmony _harmony;
        internal static Core Instance;

        private BuildableItemDefinition bedDefinition;
        private bool registered;
        private bool injectedIntoShop;
        private RegistryService registryService;
        private ShopInjector shopInjector;

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            if (sceneName == "Menu") return;
            LoggerInstance.Msg("Initializing mod...");

            Instance = this;
            try
            {
                _harmony = new HarmonyLib.Harmony("FurnitureMod.Core");
                PatchSafe(AccessTools.Method(typeof(Registry), "Awake"), postfix: new HarmonyMethod(typeof(Core), nameof(AfterRegistryAwake)));
                PatchSafe(AccessTools.Method(typeof(Registry), "RemoveRuntimeItems"), postfix: new HarmonyMethod(typeof(Core), nameof(AfterRuntimeItemsCleared)));
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Harmony patching failed: {ex.Message}");
            }

            // Load the AssetBundle from embedded resources
            loadedBundle = AssetBundleLoader.LoadEmbeddedBundle(ModConstants.BundleResourceName, LoggerInstance.Error, LoggerInstance.Msg);
            if (loadedBundle == null)
            {
                return;
            }

            // Attempt early registration in case Registry is already alive
            EnsureRegistered();
        }

        public override void OnUpdate()
        {
            // Spawn prefab when pressing F8
            if (Input.GetKeyDown(KeyCode.F8))
            {
                SpawnPrefab();
            }

            // Try to inject our items into a shop once shops are available
            TryInjectIntoTargetShop();
        }

        private void SpawnPrefab()
        {
            if (loadedBundle == null)
            {
                LoggerInstance.Error("AssetBundle not loaded!");
                return;
            }

            // Check if Player.Local is available
            if (Player.Local == null)
            {
                LoggerInstance.Error("Player.Local is not available!");
                return;
            }

            // Load the prefab from the AssetBundle
            GameObject prefab = AssetBundleLoader.LoadAsset<GameObject>(loadedBundle, ModConstants.BedAssetName, LoggerInstance.Error);
            if (prefab == null)
            {
                return;
            }

            // Instantiate the prefab in the game world
            prefabInstance = Object.Instantiate(prefab);
            if (prefabInstance != null)
            {
                LoggerInstance.Msg("Prefab instantiated successfully!");

                // Position the object in front of the player
                Vector3 playerPosition = Player.Local.transform.position;
                Vector3 playerForward = Player.Local.transform.forward;
                
                // Spawn 2 units in front of the player
                Vector3 spawnPosition = playerPosition + playerForward * 2f;
                
                prefabInstance.transform.position = spawnPosition;
                prefabInstance.transform.rotation = Player.Local.transform.rotation;

                // Apply the game's existing shader to all renderers
                ApplyGameShaderToPrefab(prefabInstance);

                LoggerInstance.Msg($"Prefab spawned in front of player at position: {spawnPosition}");
            }
            else
            {
                LoggerInstance.Error("Failed to instantiate prefab!");
            }
        }

        private void PatchSafe(MethodInfo target, HarmonyMethod prefix = null, HarmonyMethod postfix = null)
        {
            if (target == null)
            {
                return;
            }
            _harmony?.Patch(target, prefix, postfix);
        }

        public static void AfterRegistryAwake()
        {
            Instance?.EnsureRegistered();
        }

        public static void AfterRuntimeItemsCleared()
        {
            // Registry removed runtime items; re-add ours
            Instance?.EnsureRegistered();
            Instance?.MarkShopInjectionPending();
        }

        private void MarkShopInjectionPending()
        {
            injectedIntoShop = false;
        }

        private void EnsureRegistered()
        {
            // Create services lazily and register
            if (registryService == null)
            {
                var factory = new BuildableFactory(loadedBundle, ModConstants.BedAssetName, LoggerInstance);
                registryService = new RegistryService(
                    ModConstants.BedItemId,
                    () => factory.CreateFromTemplate(ModConstants.BedItemId, "Low Poly Bed", ModConstants.DefaultShopCategory),
                    LoggerInstance);
            }
            registryService.EnsureRegistered();
            bedDefinition = registryService.Definition;
            registered = registryService.Registered;
        }

        // Factory removed: now handled by BuildableFactory in Runtime namespace

        private void TryInjectIntoTargetShop()
        {
            if (injectedIntoShop)
            {
                return;
            }
            if (bedDefinition == null)
            {
                EnsureRegistered();
                if (bedDefinition == null)
                {
                    return;
                }
            }
            if (shopInjector == null && bedDefinition != null)
            {
                shopInjector = new ShopInjector(bedDefinition, LoggerInstance);
            }
            shopInjector?.TryInject();
            if (bedDefinition != null)
            {
                injectedIntoShop = true;
            }
        }

        private void ApplyGameShaderToPrefab(GameObject prefabInstance)
        {
            try
            {
                // Find the game's existing URP Lit shader
                Shader gameShader = Shader.Find("Universal Render Pipeline/Lit");
                if (gameShader == null)
                {
                    LoggerInstance.Warning("Could not find 'Universal Render Pipeline/Lit' shader. Trying alternative shaders...");
                    
                    // Try alternative shader names
                    gameShader = Shader.Find("Universal Render Pipeline/Simple Lit");
                    if (gameShader == null)
                    {
                        gameShader = Shader.Find("Standard");
                    }
                }

                if (gameShader == null)
                {
                    LoggerInstance.Error("No suitable shader found! Prefab may remain invisible.");
                    return;
                }

                LoggerInstance.Msg($"Found shader: {gameShader.name}");

                // Get all renderers in the prefab (including children)
                Renderer[] renderers = prefabInstance.GetComponentsInChildren<Renderer>();
                int shaderAppliedCount = 0;

                foreach (Renderer renderer in renderers)
                {
                    if (renderer != null && renderer.material != null)
                    {
                        // Create a new material instance with the game's shader
                        Material newMaterial = new Material(gameShader);
                        
                        // Copy the original material's main texture if it exists
                        if (renderer.material.mainTexture != null)
                        {
                            newMaterial.mainTexture = renderer.material.mainTexture;
                            LoggerInstance.Msg($"Applied texture: {renderer.material.mainTexture.name}");
                        }
                        
                        // Copy the original material's color if it exists
                        if (renderer.material.HasProperty("_Color"))
                        {
                            newMaterial.color = renderer.material.color;
                        }
                        
                        // Apply the new material to the renderer
                        renderer.material = newMaterial;
                        shaderAppliedCount++;
                    }
                }

                LoggerInstance.Msg($"Successfully applied shader to {shaderAppliedCount} renderers");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error applying shader to prefab: {ex.Message}");
            }
        }

        public override void OnDeinitializeMelon()
        {
            // Clean up the AssetBundle when the mod is unloaded
            if (loadedBundle != null)
            {
                loadedBundle.Unload(true); // Unload bundle and all loaded assets
                LoggerInstance.Msg("AssetBundle unloaded.");
            }
        }
    }
}
