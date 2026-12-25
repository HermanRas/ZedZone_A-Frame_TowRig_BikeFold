using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace TowAndBike
{
    /// <summary>Fold a parked bicycle into an inventory item; a dropped/deployed folded bicycle unfolds back into a real one.</summary>
    internal static class Bikes
    {
        private sealed class Pending { public BasicItem Item; public ItemData Data; public int Size; public Vector2 Pos; public int Attempts; public float NextTry; public int Frame = Time.frameCount; }
        private static readonly List<Pending> Queue = new List<Pending>();

        private static readonly HashSet<IntPtr> Unfolded = new HashSet<IntPtr>();

        internal static int ParseSize(string s) => int.TryParse(s, out var v) && v >= 0 && v <= 2 ? v : 1;

        // ------------------------------------------------------------------ one bike per placement

        /// <summary>After placing a deployable the game stays in placement mode with your next one of the same item.
        /// For folded bikes, stop after one: each needs its own free spot, and a failed second placement must not eat a bike.</summary>
        public static bool NextInSourcePrefix(ItemData __0, ref bool __4, ref ItemData __result)
        {
            if (__0 == null || __0.itemId != Items.BikeId) return true;
            Trace.Log("FindNextDeployableInSource after " + Trace.D(__0) + " -> blocked (null)");
            __4 = false; __result = null;
            return false;
        }

        // ------------------------------------------------------------------ Deploy from the inventory: unfold directly

        /// <summary>
        /// BasicItemUI.DeployItem prefix. The game's placement mode (ghost picture, right-click to switch to the next one)
        /// lost folded bikes, so for folded bikes skip it: spawn the bike beside the player first, and only then take the
        /// item out of its container. If anything fails the item stays where it was.
        /// </summary>
        public static bool DeployUIPrefix(BasicItemUI __instance)
        {
            ItemData data = null;
            try { data = __instance?.itemdata; } catch { }
            if (data == null || data.itemId != Items.BikeId) return true;
            if (!Plugin.DirectUnfold.Value) return true;   // default: the game's own ghost placement
            try { UnfoldFromInventory(data); }
            catch (Exception e) { Plugin.L.LogError("Unfold from inventory: " + e); Plugin.Say("Unfolding failed (see log). The folded bicycle is still in your inventory."); }
            return false;
        }

        private static int _lastUnfoldFrame = -100;

        private static void UnfoldFromInventory(ItemData data)
        {
            if (Time.frameCount - _lastUnfoldFrame <= 1) return;
            _lastUnfoldFrame = Time.frameCount;
            var player = Plugin.Player();
            if (player == null) return;

            int size = ParseSize(data.GetProperty(Items.PropSize));
            Vector2 pp = player.transform.position;
            Vector2 target = pp + new Vector2(0f, -1.5f);   // just in front of the player (down-screen); the spawner finds the nearest free spot
            if (!BicycleSpawner.TrySpawn((BicycleSize)size, target, out var bike, out var msg) || bike == null)
            {
                Plugin.Say("Not enough room to unfold the bicycle here" + (string.IsNullOrEmpty(msg) ? "" : $" ({msg})") + ". Move to open ground.");
                return;
            }

            bool removed = false;
            try { var inv = data.inventoryData; if (inv != null) removed = inv.RemoveItem(data, true); } catch (Exception e) { Plugin.L.LogWarning("RemoveItem: " + e.Message); }
            if (!removed)
                try { removed = BasicCharacterController.RemoveItemFromCharacter(player.characterData, data, true); } catch (Exception e) { Plugin.L.LogWarning("RemoveItemFromCharacter: " + e.Message); }
            if (!removed)
            {
                Plugin.L.LogWarning("Unfold from inventory: could not take the folded bike out of its container; removing the new bike again.");
                try { Despawn(bike); } catch (Exception e) { Plugin.L.LogError("Despawn after failed removal: " + e); }
                Plugin.Say("Couldn't take the folded bicycle out of that container. Move it to your inventory and try again.");
                return;
            }

            PrepareUnfolded(bike, data);
            data.SetProperty(Items.PropDone, "1");
            Unfolded.Add(data.Pointer);
            Plugin.L.LogInfo($"Unfolded from inventory at {(Vector2)bike.transform.position} (size {size}).");
            Plugin.Say($"Bicycle unfolded ({Items.SizeLabel(size)}).");
        }

        /// <summary>Empty basket (a folded bike's basket was empty) and the saved custom name.</summary>
        private static void PrepareUnfolded(BicycleController bike, ItemData data)
        {
            var bd = bike.Data;
            if (bd == null) return;
            bd.lootGenerated = true;
            try
            {
                var inv = bd.inventoryData;
                if (inv?.itemList != null)
                    while (inv.itemList.Count > 0) { if (!inv.RemoveItem(inv.itemList[0], true)) { inv.itemList.RemoveAt(0); } }
            }
            catch (Exception e) { Plugin.L.LogWarning("Clearing basket: " + e.Message); }
            string name = data.GetProperty(Items.PropName);
            if (!string.IsNullOrEmpty(name)) bd.customName = name;
        }

        private static float _lastBikeDeploy = -100f;

        public static void DeployPrefix(ItemData __0)
        {
            try { if (__0 != null && __0.itemId == Items.BikeId) _lastBikeDeploy = Time.unscaledTime; } catch { }
        }

        public static bool NextOnCharacterPrefix(ItemData __0, ref ItemData __result)
        {
            if (__0 == null || __0.itemId != Items.BikeId) return true;
            Trace.Log("FindNextDeployableOnCharacter after " + Trace.D(__0) + " -> blocked (null)");
            __result = null;
            return false;
        }

        // ------------------------------------------------------------------ unfold

        public static void ItemInitPostfix(BasicItem __instance)
        {
            try
            {
                var d = __instance?.itemData;
                if (d == null || d.itemId != Items.BikeId) return;
                // Ground objects are pooled: the same object (and even the same ItemData address) is reused for the
                // next placed bike, so re-queue it with fresh data rather than skipping it.
                foreach (var q in Queue)
                    if (q.Item != null && q.Item.Pointer == __instance.Pointer)
                    {
                        if (q.Data != null && q.Data.Pointer == d.Pointer && q.Attempts == 0 && Time.frameCount == q.Frame) return;   // same item initialised twice
                        q.Item = null;   // the older entry falls back to what it recorded
                    }
                var p = new Pending { Item = __instance, Data = d, Size = ParseSize(d.GetProperty(Items.PropSize)),
                                      Pos = VisualCenter(__instance.gameObject, __instance.transform.position) };
                Trace.Log($"ground item appeared ({__instance.GetType().Name}#{__instance.Pointer.ToInt64():X}, active={__instance.gameObject.activeInHierarchy}) at {p.Pos}: " + Trace.D(d));
                Queue.Add(p);
            }
            catch { }
        }

        /// <summary>Every frame while something is queued (the game can hide a just-placed item within a few frames).</summary>
        internal static void Tick()
        {
            if (Queue.Count == 0) return;
            foreach (var p in Queue.ToArray())
            {
                if (Time.unscaledTime < p.NextTry) continue;
                bool done = true;
                try { done = TryUnfold(p); }
                catch (Exception e) { Plugin.L.LogError("Unfold: " + e); }
                if (done) Queue.Remove(p); else p.NextTry = Time.unscaledTime + 0.5f;
            }
        }

        private static bool IsCarried(ItemData d)
        {
            try
            {
                var all = Plugin.Player()?.characterData?.GetAllCarriedItemDataList();
                if (all != null) foreach (var x in all) if (x != null && x.Pointer == d.Pointer) return true;
            }
            catch { }
            return false;
        }

        /// <returns>true when finished with this item (success or give up).</returns>
        private static bool TryUnfold(Pending p)
        {
            var item = p.Item;
            bool live = item != null && !item.WasCollected && item.gameObject != null && item.gameObject.activeInHierarchy;
            ItemData data = null;
            try { data = live ? item.itemData : p.Data; } catch { }
            if (data == null || data.WasCollected || data.itemId != Items.BikeId) { Trace.Log("queued item no longer a folded bike; skipped"); return true; }
            if (!live)
            {
                // The game hid the placed item before we got to it. The bike was already taken from the inventory, so
                // unfold it from what we recorded, unless the player has it again.
                // The game may already have reused this ItemData for a newer placed bike: then it no longer describes this one.
                int me = Queue.IndexOf(p);
                bool reused = Queue.FindIndex(q => q != p && q.Data != null && q.Data.Pointer == data.Pointer) > me;
                if (!reused)
                {
                    if (data.GetProperty(Items.PropDone) == "1") { Trace.Log("hidden ground item already unfolded: " + Trace.D(data)); return true; }
                    if (IsCarried(data)) { Trace.Log("hidden ground item is back in the inventory; nothing to do: " + Trace.D(data)); return true; }
                }
                Trace.Log($"ground item hidden before unfold; unfolding from recorded spot {p.Pos}: " + Trace.D(data));
                if (!BicycleSpawner.TrySpawn((BicycleSize)p.Size, p.Pos, out var hb, out var hmsg) || hb == null)
                {
                    p.Attempts++;
                    Trace.Log($"unfold (hidden) attempt {p.Attempts} failed ({hmsg})");
                    if (p.Attempts < 4) return false;
                    Plugin.L.LogWarning($"Unfold of hidden folded bike failed at {p.Pos}: {hmsg}. It stays a folded bike on the ground.");
                    Plugin.Say("Not enough room to unfold the bicycle here. Pick the folded bicycle up and try open ground.");
                    return true;
                }
                AlignTo(hb, p.Pos);
                if (!reused)
                {
                    PrepareUnfolded(hb, data);
                    data.SetProperty(Items.PropDone, "1");
                    try { MapController.instance?.RemoveGroundItemByItemData(data); } catch (Exception e) { Trace.Log("RemoveGroundItemByItemData: " + e.Message); }
                }
                else
                {
                    var hbd = hb.Data;
                    if (hbd != null) { hbd.lootGenerated = true; try { var inv = hbd.inventoryData; if (inv?.itemList != null) while (inv.itemList.Count > 0) { if (!inv.RemoveItem(inv.itemList[0], true)) inv.itemList.RemoveAt(0); } } catch { } }
                }
                Trace.Log($"unfolded hidden ground item into bike at {(Vector2)hb.transform.position} (data reused by a newer item: {reused})");
                Plugin.Say($"Bicycle unfolded ({Items.SizeLabel(p.Size)}).");
                return true;
            }
            if (p.Attempts == 0) Trace.Log($"ground item check: " + Trace.D(data));

            if (data.GetProperty(Items.PropDone) == "1")
            {
                // A folded bike that was already turned back into a bike showing up again (e.g. a saved copy): drop it.
                Trace.Log("stale ground copy removed: " + Trace.D(data));
                RemoveGroundItem(item); return true;
            }

            int size = ParseSize(data.GetProperty(Items.PropSize));
            Vector2 pos = VisualCenter(item.gameObject, item.transform.position);   // where the deploy preview was
            p.Pos = pos;
            bool clearAtPos = false;
            try { clearAtPos = BicycleSpawner.IsClear((BicycleSize)size, pos, 0f); } catch { }
            if (!BicycleSpawner.TrySpawn((BicycleSize)size, pos, out var bike, out var msg) || bike == null)
            {
                p.Attempts++;
                Trace.Log($"unfold attempt {p.Attempts} at {pos} failed ({msg}): " + Trace.D(data));
                if (p.Attempts < 4) return false;   // retry for ~2 s (chunk may still be loading)
                Plugin.Say("Not enough room to unfold the bicycle here" + (string.IsNullOrEmpty(msg) ? "" : $" ({msg})") +
                           ". Pick the folded bicycle up and try open ground.");
                Plugin.L.LogWarning($"Unfold failed at {pos}: {msg}; folded bike left on the ground.");
                return true;
            }

            var bd = bike.Data;
            if (bd != null)
            {
                // A folded bike's basket was empty: stop the game rolling fresh basket loot for the "new" bike.
                bd.lootGenerated = true;
                try
                {
                    var inv = bd.inventoryData;
                    if (inv?.itemList != null)
                        while (inv.itemList.Count > 0) { if (!inv.RemoveItem(inv.itemList[0], true)) { inv.itemList.RemoveAt(0); } }
                }
                catch (Exception e) { Plugin.L.LogWarning("Clearing basket: " + e.Message); }
            }

            // Line the bike's picture up with the preview square (its pivot is not at its visual centre).
            try
            {
                if (clearAtPos)
                {
                    Vector2 off = pos - VisualCenter(bike.gameObject, bike.transform.position);
                    if (off.sqrMagnitude > 0.01f && off.sqrMagnitude < 9f)
                    {
                        Vector2 np = (Vector2)bike.transform.position + off;
                        bike.transform.position = new Vector3(np.x, np.y, bike.transform.position.z);
                        var rb = bike.GetComponent<Rigidbody2D>();
                        if (rb != null) rb.position = np;
                        if (bd != null) { bd.coordinateX = np.x; bd.coordinateY = np.y; bd.worldCoordinate = np; }
                        Plugin.L.LogInfo($"Unfold: shifted bike by {off} to match the deploy spot");
                    }
                }
            }
            catch (Exception e) { Plugin.L.LogWarning("Unfold align: " + e.Message); }

            string name = data.GetProperty(Items.PropName);
            if (!string.IsNullOrEmpty(name) && bd != null) bd.customName = name;
            data.SetProperty(Items.PropDone, "1");
            Unfolded.Add(data.Pointer);
            Trace.Log($"unfolded ground item into bike at {(Vector2)bike.transform.position}: " + Trace.D(data));
            RemoveGroundItem(item);
            Plugin.Say($"Bicycle unfolded ({Items.SizeLabel(size)}).");
            return true;
        }

        /// <summary>Move the bike so its picture is centred on <paramref name="spot"/> (its pivot is not its visual centre), if that spot is free.</summary>
        private static void AlignTo(BicycleController bike, Vector2 spot)
        {
            try
            {
                Vector2 off = spot - VisualCenter(bike.gameObject, bike.transform.position);
                if (off.sqrMagnitude <= 0.01f || off.sqrMagnitude >= 9f) return;
                Vector2 np = (Vector2)bike.transform.position + off;
                bool clear = false;
                try { clear = BicycleSpawner.IsClear(bike.Data != null ? (BicycleSize)bike.Data.size : BicycleSize.Medium, np, 0f); } catch { }
                if (!clear) { Trace.Log($"align skipped: {np} not clear"); return; }
                bike.transform.position = new Vector3(np.x, np.y, bike.transform.position.z);
                var rb = bike.GetComponent<Rigidbody2D>();
                if (rb != null) rb.position = np;
                var bd = bike.Data;
                if (bd != null) { bd.coordinateX = np.x; bd.coordinateY = np.y; bd.worldCoordinate = np; }
                Trace.Log($"aligned bike by {off}");
            }
            catch (Exception e) { Plugin.L.LogWarning("Unfold align: " + e.Message); }
        }

        /// <summary>Centre of the object's visible sprites (falls back to the given position).</summary>
        private static Vector2 VisualCenter(GameObject go, Vector2 fallback)
        {
            try
            {
                bool any = false; Bounds b = default;
                foreach (var r in go.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (r == null || !r.enabled || r.sprite == null) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                if (any) return b.center;
            }
            catch { }
            return fallback;
        }

        private static void RemoveGroundItem(BasicItem item)
        {
            var dep = item.TryCast<DeployableItem>();
            if (dep != null) dep.RemoveDeployableItem();
            else MapController.instance?.RemoveGroundItemByItemData(item.itemData);

            if (item != null && !item.WasCollected && item.gameObject != null && item.gameObject.activeInHierarchy)
            {
                Plugin.L.LogWarning("Ground item still active after removal; destroying object.");
                UnityEngine.Object.Destroy(item.gameObject);
            }
        }

        // ------------------------------------------------------------------ fold

        // The fold key can reach us twice in one frame (our hotkey + the bike card's Fold row): act once.
        private static int _lastFoldFrame = -100;
        private static bool FoldedThisFrame()
        {
            if (Time.frameCount - _lastFoldFrame <= 1) return true;
            _lastFoldFrame = Time.frameCount;
            return false;
        }

        private static bool Parked(BicycleController b)
        {
            var st = b.State;
            return st == BicycleController.RideState.Parked || st == BicycleController.RideState.Fallen;
        }

        internal static BicycleController NearestParked(float range)
        {
            var player = Plugin.Player();
            if (player == null) return null;
            Vector2 pp = player.transform.position;
            BicycleController best = null;
            float bestD = range;
            foreach (var o in UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<BicycleController>()))
            {
                var b = o.TryCast<BicycleController>();
                if (b == null || b.NetworkReplica || !Parked(b)) continue;
                float d = Vector2.Distance(pp, b.transform.position);
                if (d < bestD) { bestD = d; best = b; }
            }
            return best;
        }

        internal static void FoldNearest()
        {
            if (FoldedThisFrame()) return;
            var best = NearestParked(Plugin.FoldRange.Value);
            if (best == null) { Plugin.Say("No parked bicycle within reach."); return; }
            Fold(best);
        }

        private static void FoldFromCard(BicycleController b)
        {
            try
            {
                if (FoldedThisFrame()) return;
                if (b == null || b.WasCollected) return;
                if (!Parked(b)) { Plugin.Say("Get off the bicycle before folding it."); return; }
                Fold(b);
            }
            catch (Exception e) { Plugin.L.LogError("Fold (card): " + e); }
        }

        private static void Fold(BicycleController best)
        {
            var player = Plugin.Player();
            if (player == null) return;
            if (Items.BikeAttr == null) { Plugin.Say("Folded bicycle item is not registered (see log)."); return; }

            var data = best.Data;
            if (data == null) { Plugin.Say("That bicycle has no data; can't fold it."); return; }
            var cargo = data.inventoryData;
            if (cargo != null && cargo.itemList != null && cargo.itemList.Count > 0) { Plugin.Say("Empty the bicycle's basket first."); return; }

            // First fold of each bike size: keep a snapshot of the game's own bike render as the item's icon.
            var why = Sprites.CaptureBike(best, false);
            if (why != null && why != "already have one") Plugin.L.LogInfo("Bike icon not captured: " + why);

            var item = ItemManager.instance.GetRandomDataByAttr(Items.BikeAttr, false, false);
            if (item == null) { Plugin.Say("Could not create the folded bicycle item."); return; }
            item.SetProperty(Items.PropSize, data.size.ToString());
            item.SetProperty(Items.PropName, data.customName ?? "");

            if (!player.AddItemToCharacter(item, true))
            {
                Plugin.Say($"No room in your inventory for a folded bicycle ({Plugin.BikeWidth.Value}x{Plugin.BikeHeight.Value}).");
                return;
            }

            try
            {
                Despawn(best);
                Plugin.Say($"Bicycle folded ({Items.SizeLabel(data.size)}).");
            }
            catch (Exception e)
            {
                Plugin.L.LogError("Fold/despawn failed, taking the item back: " + e);
                try { BasicCharacterController.RemoveItemFromCharacter(player.characterData, item, true); } catch { }
                Plugin.Say("Folding failed (see log).");
            }
        }

        // ------------------------------------------------------------------ "Fold" row on the bike's interaction card

        internal const string FoldAction = "TowAndBike Fold";
        private static bool _cardErrLogged;

        /// <summary>The fold key as a named game action, so the card can show its keycap and the game can fire it.</summary>
        private static void EnsureFoldAction()
        {
            var key = Plugin.FoldKey.Value.MainKey;
            var kb = GameInputManager.keyMapping_keyboard;
            if (kb != null && (!kb.ContainsKey(FoldAction) || kb[FoldAction] != key)) kb[FoldAction] = key;
            var pad = GameInputManager.keyMapping_controller;
            if (pad != null && !pad.ContainsKey(FoldAction)) pad[FoldAction] = KeyCode.None;
        }

        private static BicycleController BikeOf(Il2CppSystem.Object o)
        {
            if (o == null) return null;
            var b = o.TryCast<BicycleController>();
            if (b != null) return b;
            var go = o.TryCast<GameObject>() ?? o.TryCast<Component>()?.gameObject;
            return go != null ? go.GetComponentInParent<BicycleController>() : null;
        }

        /// <summary>InteractManager.AddInteractObjectData postfix: when a bicycle registers its card (Search / Ride), add Fold.</summary>
        public static void AddInteractPostfix(InteractObjectData __0)
        {
            try
            {
                if (!Plugin.FoldOnCard.Value || __0?.interactDataList == null || Items.BikeAttr == null) return;
                var bike = BikeOf(__0.interactObject);
                if (bike == null || bike.NetworkReplica) return;
                var rows = __0.interactDataList;
                for (int i = 0; i < rows.Count; i++) if (rows[i] != null && rows[i].interactButtonName == FoldAction) return;

                EnsureFoldAction();
                var row = new InteractData
                {
                    interactStr = "Fold",
                    interactButtonName = FoldAction,
                    holdingTime = 0f,
                };
                row.interactAction = DelegateSupport.ConvertDelegate<InteractManager.InteractDelegate>(
                    new Action<Il2CppSystem.Object>(_ => FoldFromCard(bike)));
                rows.Add(row);
            }
            catch (Exception e)
            {
                if (!_cardErrLogged) { _cardErrLogged = true; Plugin.L.LogWarning("Fold card row: " + e); }
            }
        }

        /// <summary>F8: (re)take the folded-bike icon from the nearest parked bicycle.</summary>
        internal static void CaptureIconFromNearest()
        {
            var b = NearestParked(20f);
            if (b == null) return;
            var why = Sprites.CaptureBike(b, true);
            string size = Items.SizeLabel(b.Data != null ? b.Data.size : 1);
            Plugin.Say(why == null ? $"Folded-bike icon updated from this bike ({size})." : $"Bike icon not captured: {why}.");
        }

        private static void Despawn(BicycleController b)
        {
            var data = b.Data;
            bool removed = false;
            var owner = b.OwnerData;
            if (owner?.bicycleDataList != null) removed = owner.bicycleDataList.Remove(data);
            if (!removed && b.currentChunkData?.bicycleDataList != null) removed = b.currentChunkData.bicycleDataList.Remove(data);
            Plugin.L.LogInfo($"Despawn bike: removed from chunk list={removed}");
            try { b.DetachChunk(); } catch (Exception e) { Plugin.L.LogWarning("DetachChunk: " + e.Message); }
            UnityEngine.Object.Destroy(b.gameObject);
        }
    }
}
