using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Configuration;
using HarmonyLib;
using UnityEngine;

namespace TowAndBike
{
    [BepInPlugin(Guid, "A-Frame Tow Bar & Folding Bike", Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "local.zedzone.towandbike";
        public const string Version = "1.0.0";

#if WORKSHOP
        private const bool DefaultDeployTrace = false;   // Steam Workshop build: quiet log
        internal const string Build = "Steam Workshop build";
#else
        private const bool DefaultDeployTrace = true;    // GitHub build: detailed [deploy] log for bug reports
        internal const string Build = "GitHub build";
#endif

        internal static ManualLogSource L;
        internal static Harmony H;

        internal static ConfigEntry<KeyboardShortcut> HitchKey, FoldKey, DiagKey;
        internal static ConfigEntry<int> IronTubeId, IronWireId, TubeCount, WireCount;
        internal static ConfigEntry<int> BikeWidth, BikeHeight, AFrameWidth, AFrameHeight;
        internal static ConfigEntry<bool> FoldOnCard, DirectUnfold, DeployTrace;
        internal static ConfigEntry<float> BikeWeight, AFrameWeight, AFrameLength, HitchRange, MaxTowRatio, FoldRange, CarSearchRange;

        public override void Load()
        {
            L = Log;
            HitchKey = Config.Bind("Keys", "HitchToggle", new KeyboardShortcut(KeyCode.J),
                "Near (or driving) the vehicle with the A-frame: couple the car behind it, or uncouple.");
            FoldKey = Config.Bind("Keys", "FoldBike", new KeyboardShortcut(KeyCode.K),
                "Fold the nearest parked bicycle into your inventory.");
            DiagKey = Config.Bind("Keys", "Diagnostics", new KeyboardShortcut(KeyCode.F8),
                "Write nearby vehicle / bike / interaction details to BepInEx\\LogOutput.log.");

            IronTubeId = Config.Bind("AFrameRecipe", "IronTubeItemId", 10, "Item id used as 'iron pipe' (10 = Iron Tube).");
            IronWireId = Config.Bind("AFrameRecipe", "IronWireItemId", 12, "Item id of Iron Wire.");
            TubeCount = Config.Bind("AFrameRecipe", "IronTubeCount", 6, "");
            WireCount = Config.Bind("AFrameRecipe", "IronWireCount", 7, "");

            AFrameWidth = Config.Bind("AFrame", "InventoryWidth", 4, "");
            AFrameHeight = Config.Bind("AFrame", "InventoryHeight", 3, "");
            AFrameWeight = Config.Bind("AFrame", "WeightKg", 14f, "");
            AFrameLength = Config.Bind("AFrame", "BarLength", 0.6f,
                "How far the coupler sits in front of the towed car's bumper (world units).");
            HitchRange = Config.Bind("AFrame", "HitchRange", 2.5f,
                "Max distance between the tow vehicle's hitch and the towed car's coupler to allow coupling.");
            MaxTowRatio = Config.Bind("AFrame", "MaxTowRatio", 1.0f,
                "The towed vehicle must weigh less than (tow vehicle weight x this). 1.0 = only lighter vehicles.");
            CarSearchRange = Config.Bind("AFrame", "CarSearchRange", 12f,
                "How close you must be to the vehicle with the A-frame when pressing the hitch key.");

            BikeWidth = Config.Bind("FoldedBike", "InventoryWidth", 12, "Folded bike footprint (cells). Can be rotated in inventory.");
            BikeHeight = Config.Bind("FoldedBike", "InventoryHeight", 6, "");
            BikeWeight = Config.Bind("FoldedBike", "WeightKg", 12f, "");
            FoldRange = Config.Bind("FoldedBike", "FoldRange", 3f, "How close you must be to a parked bike to fold it.");
            FoldOnCard = Config.Bind("FoldedBike", "FoldOnInteractCard", true,
                "Add a 'Fold' row (with the fold key) to a bicycle's Search / Ride card. Set false if it causes trouble; the fold key still works.");
            DirectUnfold = Config.Bind("FoldedBike", "DeployUnfoldsDirectly", false,
                "true = Deploy from the inventory unfolds the bike right beside you, skipping the game's ghost placement. false = the game's normal placement.");
            DeployTrace = Config.Bind("Debug", "LogDeploySteps", DefaultDeployTrace,
                "Write every step of a folded bike's deploy / placement to the log (lines start with [deploy]).");

            H = new Harmony(Guid);
            int ok = 0, fail = 0;
            void P(Type t, string method, Type[] args, Type hooks, string prefix = null, string postfix = null)
            {
                try
                {
                    var m = args == null ? AccessTools.Method(t, method) : AccessTools.Method(t, method, args);
                    if (m == null) { fail++; L.LogWarning($"Hook target missing: {t.Name}.{method}"); return; }
                    H.Patch(m,
                        prefix == null ? null : new HarmonyMethod(hooks, prefix),
                        postfix == null ? null : new HarmonyMethod(hooks, postfix));
                    ok++;
                }
                catch (Exception e) { fail++; L.LogError($"Hook failed: {t.Name}.{method}: {e}"); }
            }

            // ---- items, recipes, names, sprites, unlocks
            P(typeof(ItemManager), "Init", Type.EmptyTypes, typeof(Items), postfix: nameof(Items.ManagerReady));
            P(typeof(ItemManager), "InitializeLootTable", Type.EmptyTypes, typeof(Items), postfix: nameof(Items.ManagerReady));
            P(typeof(ItemManager), "GetItemAttrById", new[] { typeof(int) }, typeof(Items), prefix: nameof(Items.AttrPrefix));
            P(typeof(ItemManager), "FindItemAttrById", new[] { typeof(int) }, typeof(Items), prefix: nameof(Items.AttrPrefix));
            P(typeof(ItemManager), "GetItemSprite", new[] { typeof(int) }, typeof(Items), prefix: nameof(Items.SpriteByIdPrefix));
            P(typeof(ItemManager), "GetItemSprite", new[] { typeof(ItemData) }, typeof(Items), prefix: nameof(Items.SpriteByDataPrefix));
            P(typeof(ItemAttr), "get_ItemName", Type.EmptyTypes, typeof(Items), prefix: nameof(Items.NamePrefix));
            P(typeof(ItemAttr), "get_ItemName_EN", Type.EmptyTypes, typeof(Items), prefix: nameof(Items.NamePrefix));
            P(typeof(ItemAttr), "get_ItemDescription", Type.EmptyTypes, typeof(Items), prefix: nameof(Items.DescPrefix));
            P(typeof(ItemAttr), "get_ItemDescription_EN", Type.EmptyTypes, typeof(Items), prefix: nameof(Items.DescPrefix));
            P(typeof(ItemData), "GetItemName", Type.EmptyTypes, typeof(Items), postfix: nameof(Items.ItemDataNamePostfix));
            P(typeof(TechNodeManager), "IsItemUnlocked", new[] { typeof(int) }, typeof(Items), prefix: nameof(Items.UnlockPrefix));

            P(typeof(ItemManager), "GetEligibleLootAttrsByType", null, typeof(Items), postfix: nameof(Items.EligibleLootPostfix));
            P(typeof(ItemManager), "PickWeightedByRarity", null, typeof(Items), prefix: nameof(Items.PickWeightedPrefix));
            P(typeof(ItemManager), "GetRandomItemAttr", Type.EmptyTypes, typeof(Items), postfix: nameof(Items.RandomAttrPostfix));
            P(typeof(ItemCodexIndex), "Build", Type.EmptyTypes, typeof(Items), postfix: nameof(Items.CodexBuildPostfix));

            // ---- A-frame towing
            P(typeof(VehicleMods), "TryGetSlotOfItem", null, typeof(Towing), postfix: nameof(Towing.SlotPostfix));
            P(typeof(BasicVehicle), "HasTowHookMod", Type.EmptyTypes, typeof(Towing), postfix: nameof(Towing.HasTowHookPostfix));
            P(typeof(BasicVehicle), "GetHitchProvided", Type.EmptyTypes, typeof(Towing), postfix: nameof(Towing.HitchProvidedPostfix));
            P(typeof(BasicVehicle), "CanTow", new[] { typeof(BasicVehicle) }, typeof(Towing), nameof(Towing.CanTowPrefix), nameof(Towing.CanTowPostfix));
            P(typeof(BasicVehicle), "TryRestoreLinkTo", new[] { typeof(BasicVehicle) }, typeof(Towing), prefix: nameof(Towing.RestoreLinkToPrefix));
            P(typeof(BasicVehicle), "RestoreTowLinkOnInit", Type.EmptyTypes, typeof(Towing), prefix: nameof(Towing.RestoreOnInitPrefix));

            // ---- folding bike: a dropped / deployed folded bike turns back into a real bike
            P(typeof(BasicItem), "Init", Type.EmptyTypes, typeof(Bikes), postfix: nameof(Bikes.ItemInitPostfix));
            P(typeof(DeployableItem), "Init", Type.EmptyTypes, typeof(Bikes), postfix: nameof(Bikes.ItemInitPostfix));
            P(typeof(InteractManager), "AddInteractObjectData", new[] { typeof(InteractObjectData) }, typeof(Bikes), postfix: nameof(Bikes.AddInteractPostfix));
            P(typeof(BasicItemUI), "DeployItem", Type.EmptyTypes, typeof(Bikes), prefix: nameof(Bikes.DeployUIPrefix));
            P(typeof(HumanCharacterController), "DeployItem", new[] { typeof(ItemData) }, typeof(Bikes), prefix: nameof(Bikes.DeployPrefix));
            P(typeof(HumanCharacterController), "FindNextDeployableInSource", null, typeof(Bikes), prefix: nameof(Bikes.NextInSourcePrefix));
            P(typeof(HumanCharacterController), "FindNextDeployableOnCharacter", new[] { typeof(ItemData) }, typeof(Bikes), prefix: nameof(Bikes.NextOnCharacterPrefix));

            // ---- deploy tracing (folded bikes only)
            P(typeof(BasicItemUI), "DeployItem", Type.EmptyTypes, typeof(Trace), prefix: nameof(Trace.UIDeployPrefix));
            P(typeof(BasicItemUI), "TakeItemToPlayerForDeploy", Type.EmptyTypes, typeof(Trace), postfix: nameof(Trace.TakeForDeployPostfix));
            P(typeof(HumanCharacterController), "DeployItem", new[] { typeof(ItemData) }, typeof(Trace), nameof(Trace.HccDeployPrefix), nameof(Trace.HccDeployPostfix));
            P(typeof(HumanCharacterController), "ContinueDeployAfterPlaced", null, typeof(Trace), prefix: nameof(Trace.ContinuePrefix));
            P(typeof(HumanCharacterController), "RemoveItemFromCharacter", new[] { typeof(ItemData) }, typeof(Trace), postfix: nameof(Trace.CharRemovePostfix));
            P(typeof(BasicCharacterController), "RemoveItemFromCharacter", new[] { typeof(CharacterData), typeof(ItemData), typeof(bool) }, typeof(Trace), postfix: nameof(Trace.CharRemoveStaticPostfix));
            P(typeof(BasicCharacterController), "AddItemToCharacter", new[] { typeof(ItemData), typeof(bool) }, typeof(Trace), postfix: nameof(Trace.CharAddPostfix));
            P(typeof(InventoryData), "RemoveItem", new[] { typeof(ItemData), typeof(bool) }, typeof(Trace), postfix: nameof(Trace.InvRemovePostfix));
            P(typeof(InventoryData), "AddItem", new[] { typeof(ItemData), typeof(bool) }, typeof(Trace), postfix: nameof(Trace.InvAddPostfix));
            P(typeof(InventoryData), "TryAddItem", new[] { typeof(ItemData), typeof(bool), typeof(bool) }, typeof(Trace), postfix: nameof(Trace.InvTryAddPostfix));

            // ---- folded-bike pictures per bike size (inventory slots only ask by item id)
            foreach (var m in new[] { "Init", "RefreshItemUI", "RefreshItemUIIconSpriteImmediate", "RefreshItemUIIconIfAlive" })
                P(typeof(BasicItemUI), m, null, typeof(Items), postfix: nameof(Items.ItemUIPostfix));
            P(typeof(DeployableItem), "GetDeployItemSprite", Type.EmptyTypes, typeof(Items), postfix: nameof(Items.DeploySpritePostfix));
            P(typeof(DeployableItem_Sleepingbag), "GetDeployItemSprite", Type.EmptyTypes, typeof(Items), postfix: nameof(Items.DeploySpritePostfix));

            AddComponent<Runner>();
            L.LogInfo($"READY {Version} ({Build}): hooks ok={ok} failed={fail}; keys hitch={HitchKey.Value} fold={FoldKey.Value} diag={DiagKey.Value}");
        }

        internal static void Say(string text)
        {
            L.LogInfo("[msg] " + text);
            // Speech bubble over the player (same as the campfire's "looks cooked"), plus the message feed as backup.
            try { Player()?.ShowDialogueBubble(text, 4f); }
            catch (Exception e) { L.LogWarning("speech bubble: " + e.Message); }
            try
            {
                var panel = InformationMassagePanel.instance;
                if (panel != null) panel.ShowMassage(text, true);
            }
            catch (Exception e) { L.LogWarning("message panel: " + e.Message); }
        }

        internal static HumanCharacterController Player()
        {
            try { return GameController.instance?.playerCharacter; } catch { return null; }
        }
    }

    public class Runner : MonoBehaviour
    {
        public Runner(IntPtr ptr) : base(ptr) { }

        private float _nextScan, _nextErrLog;

        private void Update()
        {
            try
            {
                if (Plugin.HitchKey.Value.IsDown()) Towing.ToggleHitch();
                if (Plugin.FoldKey.Value.IsDown()) Bikes.FoldNearest();
                if (Plugin.DiagKey.Value.IsDown())
                {
                    Diag.Dump();
                    var pl = Plugin.Player();
                    if (pl != null) { int n = Trace.CountCarried(pl, out var list); Plugin.L.LogInfo($"[deploy] F8: folded bikes carried = {n}{list}"); }
                }

                Trace.Watch();
                float now = Time.unscaledTime;
                Bikes.Tick();
                if (now >= _nextScan) { _nextScan = now + 2f; Towing.Scan(); }
            }
            catch (Exception e)
            {
                if (Time.unscaledTime >= _nextErrLog) { _nextErrLog = Time.unscaledTime + 10f; Plugin.L.LogError("Runner: " + e); }
            }
        }
    }
}
