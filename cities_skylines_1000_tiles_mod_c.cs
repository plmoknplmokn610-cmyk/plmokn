// ThousandTilesMod.cs
// Drop the compiled DLL into Cities: Skylines\Files\Mods\ThousandTilesMod\
// This is a best-effort mod that attempts to increase the game's tile limit to 1000 by
// (1) reflection: searching for private fields containing "tile"+"max" and setting them,
// (2) optionally patching methods if available.
// NOTE: Game APIs change between versions. If a specific field/method name has changed,
// the reflection attempts below will try many likely names but may still require manual tuning.

using System;
using System.Linq;
using System.Reflection;
using ColossalFramework;
using ICities;
using HarmonyLib;
using UnityEngine;

namespace ThousandTilesMod
{
    public class ThousandTilesMod : IUserMod
    {
        public string Name => "1000 Tiles (best-effort)";
        public string Description => "Attempts to unlock up to 1000 tiles. Use with caution — may crash or be very slow.";
    }

    // LoadingExtensionBase runs code when level is loaded.
    public class ThousandTilesLoader : LoadingExtensionBase
    {
        public override void OnCreated(ILoading loading)
        {
            base.OnCreated(loading);
            TilePatcher.Init();
        }

        public override void OnLevelLoaded(LoadMode mode)
        {
            base.OnLevelLoaded(mode);
            TilePatcher.ApplyPatch();
        }
    }

    public static class TilePatcher
    {
        static bool _initialized = false;
        static bool _patched = false;
        const int TARGET_TILES = 1000; // change here if you want a different limit

        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;

            try
            {
                var harmony = new Harmony("com.example.thousandtiles");
                // Keep harmony instance in case later you want to unpatch.
                Debug.Log("[1000Tiles] Harmony ready.");
            }
            catch (Exception e)
            {
                Debug.Log("[1000Tiles] Harmony init failed: " + e);
            }
        }

        public static void ApplyPatch()
        {
            if (_patched) return;
            _patched = true;

            try
            {
                // 1) Try to set likely private fields on various manager singletons.
                TrySetFields(LoadingManager.instance, TARGET_TILES);
                TrySetFields(TerrainManager.instance, TARGET_TILES);
                TrySetFields(SimulationManager.instance, TARGET_TILES);

                // 2) Try to find and patch any methods that calculate tile limits (fallback)
                TryPatchMethodsWithTileKeyword(TARGET_TILES);

                Debug.Log("[1000Tiles] ApplyPatch finished.");
            }
            catch (Exception e)
            {
                Debug.Log("[1000Tiles] ApplyPatch error: " + e);
            }
        }

        static void TrySetFields(object instance, int value)
        {
            if (instance == null) return;
            var t = instance.GetType();
            var fields = t.GetFields(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public | BindingFlags.Static);
            foreach (var f in fields)
            {
                try
                {
                    string name = f.Name.ToLower();
                    // heuristic: field names that mention "tile" and "max" or "tiles" and "default"
                    if ((name.Contains("tile") || name.Contains("tiles")) && (name.Contains("max") || name.Contains("default") || name.Contains("count") || name.Contains("limit")))
                    {
                        if (f.FieldType == typeof(int))
                        {
                            f.SetValue(instance, value);
                            Debug.Log($"[1000Tiles] Set int field {t.Name}.{f.Name} -> {value}");
                        }
                        else if (f.FieldType == typeof(short))
                        {
                            f.SetValue(instance, (short)Math.Min(short.MaxValue, value));
                            Debug.Log($"[1000Tiles] Set short field {t.Name}.{f.Name} -> {value}");
                        }
                        else if (f.FieldType == typeof(uint))
                        {
                            f.SetValue(instance, (uint)value);
                            Debug.Log($"[1000Tiles] Set uint field {t.Name}.{f.Name} -> {value}");
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.Log($"[1000Tiles] Field set error on {f.Name}: {e.Message}");
                }
            }
        }

        static void TryPatchMethodsWithTileKeyword(int value)
        {
            // This attempts to find methods whose names contain "tile" and return an int,
            // then applies a postfix patch to replace the return value with TARGET_TILES.
            // It's a blunt instrument — if it matches a wrong method it could break things.

            var managers = new[] { typeof(LoadingManager), typeof(TerrainManager), typeof(SimulationManager) };
            var harmony = new Harmony("com.example.thousandtiles.patch");

            foreach (var mtype in managers)
            {
                try
                {\                    var methods = mtype.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                    foreach (var mi in methods.Where(x => x.Name.ToLower().Contains("tile") && x.ReturnType == typeof(int) && x.GetParameters().Length == 0))
                    {
                        try
                        {
                            var postfix = new HarmonyMethod(typeof(TilePatcher).GetMethod(nameof(TilePostfix), BindingFlags.Static | BindingFlags.NonPublic));
                            harmony.Patch(mi, postfix: postfix);
                            Debug.Log($"[1000Tiles] Patched {mtype.Name}.{mi.Name}()");
                        }
                        catch (Exception e)
                        {
                            Debug.Log($"[1000Tiles] Failed to patch {mi.Name}: {e.Message}");
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.Log($"[1000Tiles] Error scanning {mtype.Name}: {e.Message}");
                }
            }
        }

        // Postfix used by Harmony: will replace result with TARGET_TILES.
        static void TilePostfix(ref int __result)
        {
            __result = TARGET_TILES;
        }
    }
}

/*
About.xml (place in the same mod folder under "About" if you want Steam workshop compatibility):

<?xml version="1.0" encoding="utf-8"?>
<About>
  <name>1000 Tiles (best-effort)</name>
  <author>YourName</author>
  <version>1.0.0</version>
  <description>Attempts to unlock up to 1000 tiles. Use with caution — may crash or be very slow. Back up saves before use.</description>
  <url>https://example.com</url>
</About>

*/

/* README (quick):

1) Requirements to compile:
   - Visual Studio / dotnet
   - Reference assemblies (copy into your project references):
       * Assembly-CSharp.dll (Cities: Skylines game folder) 
       * UnityEngine.dll
       * ColossalFramework.dll
       * ICities.dll (if available in your game install)
       * HarmonyLib.dll (you can add Harmony via NuGet or include dll)

2) Build the project as a .NET 3.5 / compatible assembly (match game Unity runtime version for your installed CSL).

3) Installation for testing locally:
   - Create folder: Cities_Skylines\Files\Mods\1000Tiles\
   - Copy your compiled ThousandTilesMod.dll there.
   - Optionally add an "About" folder with About.xml and preview image.
   - Launch the game and enable the mod in Content Manager -> Mods.

4) Warning:
   - Increasing tile count to 1000 will massively increase memory and CPU usage — the game will likely crash or run *extremely* slowly unless you have enormous resources.
   - Back up your saves before testing.
   - If the game updates, the reflection heuristics may stop working — you'll have to inspect the game assemblies (dnSpy/ILSpy) to find the exact field/method names and update the code.

*/
