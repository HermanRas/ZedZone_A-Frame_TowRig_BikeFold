using System;
using UnityEngine;

namespace TowAndBike
{
    /// <summary>
    /// Logging for the folded bike's trip through the game's deploy (ghost placement) flow, to find where bikes vanish.
    /// Every line starts with "[deploy]". Only folded-bike items are logged, plus the deploy-mode state while one is involved.
    /// </summary>
    internal static class Trace
    {
        internal static bool On => Plugin.DeployTrace.Value;

        internal static void Log(string s) { if (On) Plugin.L.LogInfo($"[deploy] f{Time.frameCount} " + s); }

        internal static bool IsBike(ItemData d) { try { return d != null && d.itemId == Items.BikeId; } catch { return false; } }

        internal static string D(ItemData d)
        {
            if (d == null) return "null";
            try
            {
                string inv = Inv(d.inventoryData);
                return $"bike#{d.Pointer.ToInt64():X}(size {d.GetProperty(Items.PropSize)}, done={d.GetProperty(Items.PropDone)}, in {inv} @{d.inventoryCoordinate})";
            }
            catch (Exception e) { return "bike?(" + e.Message + ")"; }
        }

        internal static string Inv(InventoryData inv)
        {
            if (inv == null) return "none";
            string t = null;
            try { t = inv.inventoryTitleName; } catch { }
            return $"inv#{inv.Pointer.ToInt64():X}" + (string.IsNullOrEmpty(t) ? "" : $"'{t}'");
        }

        // ------------------------------------------------------------------ hooks

        public static void UIDeployPrefix(BasicItemUI __instance)
        {
            try { var d = __instance?.itemdata; if (IsBike(d)) Log("Item menu > Deploy: " + D(d)); } catch { }
        }

        public static void TakeForDeployPostfix(BasicItemUI __instance, bool __result)
        {
            try { var d = __instance?.itemdata; if (IsBike(d)) Log($"TakeItemToPlayerForDeploy -> {__result}: " + D(d)); } catch { }
        }

        public static void HccDeployPrefix(ItemData __0)
        {
            if (IsBike(__0)) Log("DeployItem (placing) start: " + D(__0));
        }

        public static void HccDeployPostfix(ItemData __0, bool __result)
        {
            if (IsBike(__0)) Log($"DeployItem (placing) -> {__result}: " + D(__0));
        }

        public static void ContinuePrefix(ItemData __0, InventoryData __1)
        {
            if (IsBike(__0)) Log($"ContinueDeployAfterPlaced: placed {D(__0)}, source {Inv(__1)}");
        }

        public static void InvRemovePostfix(InventoryData __instance, ItemData __0, bool __result)
        {
            if (IsBike(__0)) Log($"InventoryData.RemoveItem from {Inv(__instance)} -> {__result}: " + D(__0));
        }

        public static void InvAddPostfix(InventoryData __instance, ItemData __0)
        {
            if (IsBike(__0)) Log($"InventoryData.AddItem into {Inv(__instance)}: " + D(__0));
        }

        public static void InvTryAddPostfix(InventoryData __instance, ItemData __0, bool __result)
        {
            if (IsBike(__0)) Log($"InventoryData.TryAddItem into {Inv(__instance)} -> {__result}: " + D(__0));
        }

        public static void CharRemoveStaticPostfix(ItemData __1, bool __result)
        {
            if (IsBike(__1)) Log($"RemoveItemFromCharacter -> {__result}: " + D(__1));
        }

        public static void CharRemovePostfix(ItemData __0, bool __result)
        {
            if (IsBike(__0)) Log($"Player.RemoveItemFromCharacter -> {__result}: " + D(__0));
        }

        public static void CharAddPostfix(ItemData __0, bool __result)
        {
            if (IsBike(__0)) Log($"AddItemToCharacter -> {__result}: " + D(__0));
        }

        // ------------------------------------------------------------------ state watcher (called every frame)

        private static bool _wasDeploying;
        private static IntPtr _lastGo = IntPtr.Zero;
        private static int _lastCarried = -1;
        private static float _nextCount;

        internal static void Watch()
        {
            if (!On) return;
            var p = Plugin.Player();
            if (p == null) return;

            bool dep = false; GameObject go = null;
            try { dep = p.isDeployingItem; go = p.deployingItemGO; } catch { }
            IntPtr gp = go == null ? IntPtr.Zero : go.Pointer;
            if (dep != _wasDeploying || gp != _lastGo)
            {
                string name = "none";
                try { if (go != null) name = go.name; } catch { }
                Log($"deploy mode={dep}, ghost={name}#{gp.ToInt64():X}");
                _wasDeploying = dep; _lastGo = gp;
                _nextCount = 0f;   // recount now
            }

            if (Time.unscaledTime < _nextCount) return;
            _nextCount = Time.unscaledTime + (dep ? 0.25f : 1f);
            int n = CountCarried(p, out string list);
            if (n != _lastCarried)
            {
                Log($"folded bikes carried: {(_lastCarried < 0 ? "?" : _lastCarried.ToString())} -> {n} {list}");
                _lastCarried = n;
            }
        }

        internal static int CountCarried(HumanCharacterController p, out string list)
        {
            int n = 0; list = "";
            try
            {
                var all = p.characterData?.GetAllCarriedItemDataList();
                if (all == null) return 0;
                var sb = new System.Text.StringBuilder();
                foreach (var d in all)
                {
                    if (!IsBike(d)) continue;
                    n++;
                    sb.Append("\n    ").Append(D(d));
                }
                list = sb.ToString();
            }
            catch (Exception e) { list = "(count failed: " + e.Message + ")"; }
            return n;
        }
    }
}
