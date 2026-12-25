using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Il2Gen = Il2CppSystem.Collections.Generic;

namespace TowAndBike
{
    /// <summary>Registers the two new items (cloned from vanilla definitions) and their recipe.</summary>
    internal static class Items
    {
        public const int AFrameId = 1879002039;     // A-Frame Tow Bar
        public const int BikeId = 1879000910;       // Folded Bicycle
        public const int SleepingBagId = 910;       // Portable Sleeping Bag (deployable base for the bike item)
        internal static int TowHookId = 2039;       // refreshed from VehicleMods.ItemTowHook at runtime

        internal const string PropSize = "towandbike.size";
        internal const string PropName = "towandbike.name";
        internal const string PropDone = "towandbike.unfolded";

        internal static ItemAttr AFrameAttr, BikeAttr;

        private const string AFrameName = "A-Frame Tow Bar";
        private const string BikeName = "Folded Bicycle";

        private static string AFrameDesc =>
            "A welded A-frame tow bar for flat-towing a car behind a bigger vehicle.\n" +
            "Install it in the tow vehicle's Tow Hitch slot (e.g. the RV). Reverse until the rear is at the nose of the car to take along, " +
            $"then press [{Plugin.HitchKey.Value}] to couple. Press it again to uncouple.\n" +
            "Works with any car; it also tows ordinary trailers.";

        private static string BikeDesc =>
            "A bicycle folded down for transport.\n" +
            "Choose Deploy and place it like a sleeping bag (or drop it on open ground): it unfolds into a rideable bicycle.\n" +
            $"To fold a parked bicycle, walk up to it and choose Fold [{Plugin.FoldKey.Value}] (its basket must be empty).";

        // ------------------------------------------------------------------ registration

        public static void ManagerReady(ItemManager __instance)
        {
            try { Register(__instance); }
            catch (Exception e) { Plugin.L.LogError("Item registration failed: " + e); }
        }

        private static void Register(ItemManager m)
        {
            if (m == null || m.itemAttrDic == null) return;
            try { if (VehicleMods.ItemTowHook > 0) TowHookId = VehicleMods.ItemTowHook; } catch { }

            // --- A-frame (clone of the Tow Hitch so it behaves as a vehicle part item)
            var tow = Raw(m, TowHookId);
            if (tow == null) Plugin.L.LogError($"Tow Hitch item {TowHookId} not found; A-frame not registered.");
            else
            {
                if (AFrameAttr == null) AFrameAttr = Clone(tow);
                var a = AFrameAttr;
                Setup(a, AFrameId, AFrameName, AFrameDesc, Plugin.AFrameWidth.Value, Plugin.AFrameHeight.Value, Plugin.AFrameWeight.Value);
                a.itemPrice = tow.itemPrice * 2.5f;
                a.unlockByDefault = tow.unlockByDefault;
                if (!Claim(m, a)) AFrameAttr = null;
                else
                {
                    a.recipeDataAry = new Il2CppReferenceArray<RecipeData>(new[] { BuildAFrameRecipe(tow) });
                    try { m.UnregisterModRecipes(AFrameId); } catch { }
                    m.RegisterModRecipes(a);
                    var r = a.recipeDataAry[0];
                    Plugin.L.LogInfo($"A-frame registered id={AFrameId} (base tow hitch {TowHookId} '{tow.itemName}'); recipe platform={r.craftPlatform} tool={r.toolType} " +
                                     $"minutes={r.craftTime * 1440f:0} ingredients: {Ingredients(m, r)}");
                }
            }

            // --- Folded bicycle (clone of the portable sleeping bag so it has the Deploy action)
            var bag = Raw(m, SleepingBagId);
            if (bag == null) Plugin.L.LogError($"Sleeping bag item {SleepingBagId} not found; folded bicycle not registered.");
            else
            {
                if (BikeAttr == null) BikeAttr = Clone(bag);
                var b = BikeAttr;
                Setup(b, BikeId, BikeName, BikeDesc, Plugin.BikeWidth.Value, Plugin.BikeHeight.Value, Plugin.BikeWeight.Value);
                b.itemPrice = Math.Max(bag.itemPrice, 1f) * 4f;
                b.unlockByDefault = true;
                b.recipeDataAry = new Il2CppReferenceArray<RecipeData>(0);
                if (!Claim(m, b)) BikeAttr = null;
                else Plugin.L.LogInfo($"Folded bicycle registered id={BikeId} (base '{bag.itemName}', type {b.GetIl2CppType().Name}); size {b.itemSize.x}x{b.itemSize.y}");
            }
        }

        private static ItemAttr Raw(ItemManager m, int id) => m.itemAttrDic.ContainsKey(id) ? m.itemAttrDic[id] : null;

        private static bool Claim(ItemManager m, ItemAttr attr)
        {
            var existing = Raw(m, attr.itemId);
            if (existing != null && existing.Pointer != attr.Pointer)
            {
                Plugin.L.LogError($"Item id {attr.itemId} already belongs to '{existing.itemName}'. Not overriding.");
                return false;
            }
            m.itemAttrDic[attr.itemId] = attr;
            // The Item Wiki (ItemCodexIndex) is built from itemList, not the dictionary.
            try
            {
                var list = m.itemList;
                if (list != null)
                {
                    bool present = false;
                    for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].itemId == attr.itemId) { present = true; break; }
                    if (!present)
                    {
                        list.Add(attr);
                        var built = ItemCodexIndex.entryAttrs;
                        if (built != null && built.Count > 0) ItemCodexIndex.Build();   // wiki already indexed: re-index
                    }
                }
            }
            catch (Exception e) { Plugin.L.LogWarning("Item wiki registration: " + e.Message); }
            return true;
        }

        private static ItemAttr Clone(ItemAttr original)
        {
            var c = UnityEngine.Object.Instantiate((UnityEngine.Object)original).TryCast<ItemAttr>();
            if (c == null) throw new InvalidOperationException("Cannot clone item definition " + original.itemId);
            c.hideFlags = HideFlags.HideAndDontSave;
            c.itemFeatures = new Il2Gen.List<ItemFeatureType>();
            if (original.itemFeatures != null)
                for (int i = 0; i < original.itemFeatures.Count; i++) c.itemFeatures.Add(original.itemFeatures[i]);
            c.itemFeatureDataDic = new Il2Gen.Dictionary<ItemFeatureType, ItemFeature>();
            if (original.itemFeatureDataDic != null)
                foreach (var kv in original.itemFeatureDataDic) c.itemFeatureDataDic[kv.Key] = kv.Value;
            c.itemFeatureConfigDatas = original.itemFeatureConfigDatas;
            c.itemFeatureTemp = original.itemFeatureTemp;
            return c;
        }

        private static void Setup(ItemAttr a, int id, string name, string desc, int w, int h, float kg)
        {
            a.itemId = id;
            a.isMissingMod = false;
            a.itemName = name;
            a.itemName_Runtime = name;
            a.itemDescription = desc;
            // Cached / localized copies cloned from the base item (the Item Wiki reads these).
            try { a.itemDescription_WithLanguage = desc; a.runtimeItemDescription = desc; } catch { }
            try { a.modLocaleName = name; a.modLocaleDescription = desc; } catch { }
            a.itemSize = new Vector2Int(Math.Max(1, w), Math.Max(1, h));
            a.weight = kg;
            a.stackNumber = 1;
            a.hiddenItem = false;
            a.generateItemInRoom = false;
            a.generateItemInField = false;
            a.generateItemInCoastFloat = 0f;
            a.disassembleData = null;   // no free materials from taking it apart
        }

        private static RecipeData BuildAFrameRecipe(ItemAttr tow)
        {
            RecipeData r = null;
            if (tow.recipeDataAry != null && tow.recipeDataAry.Length > 0 && tow.recipeDataAry[0] != null)
            {
                r = tow.recipeDataAry[0].CopyRecipeData();
                r.craftTime *= 1.5f;
            }
            if (r == null) r = new RecipeData { craftTime = 90f / 1440f, outputBodyPartIndex = -1 };
            r.itemId = AFrameId;
            r.outputItemNumber = 1;
            r.craftPlatform = CraftPlatform.workbench;   // the Advanced Workbench
            r.recipeItems = new Il2Gen.List<RecipeItemData>();
            r.recipeItems.Add(new RecipeItemData { itemId = TowHookId, itemNumber = 1 });
            r.recipeItems.Add(new RecipeItemData { itemId = Plugin.IronTubeId.Value, itemNumber = Plugin.TubeCount.Value });
            r.recipeItems.Add(new RecipeItemData { itemId = Plugin.IronWireId.Value, itemNumber = Plugin.WireCount.Value });
            return r;
        }

        private static string Ingredients(ItemManager m, RecipeData r)
        {
            var s = "";
            for (int i = 0; i < r.recipeItems.Count; i++)
            {
                var ri = r.recipeItems[i];
                var at = Raw(m, ri.itemId);
                s += $"{ri.itemNumber}x {(at != null ? at.itemName : "?")}({ri.itemId}) ";
            }
            return s;
        }

        // ------------------------------------------------------------------ hooks

        public static bool AttrPrefix(int __0, ref ItemAttr __result)
        {
            if (__0 == AFrameId && AFrameAttr != null) { __result = AFrameAttr; return false; }
            if (__0 == BikeId && BikeAttr != null) { __result = BikeAttr; return false; }
            return true;
        }

        public static bool SpriteByIdPrefix(ItemManager __instance, ref int __0, ref Sprite __result)
        {
            if (__0 != AFrameId && __0 != BikeId) return true;
            var s = __0 == AFrameId ? Sprites.AFrame(__instance) : Sprites.Bike(__instance, -1);
            if (s != null) { __result = s; return false; }
            __0 = __0 == AFrameId ? TowHookId : SleepingBagId;   // fall back to the base item's picture
            return true;
        }

        public static bool SpriteByDataPrefix(ItemManager __instance, ItemData __0, ref Sprite __result)
        {
            if (__0 == null) return true;
            int id = __0.itemId;
            if (id != AFrameId && id != BikeId) return true;
            Sprite s;
            if (id == AFrameId) s = Sprites.AFrame(__instance);
            else
            {
                int size = -1;
                try { size = Bikes.ParseSize(__0.GetProperty(PropSize)); } catch { }
                s = Sprites.Bike(__instance, size);
            }
            if (s == null) return true;
            __result = s;
            return false;
        }

        /// <summary>Inventory slots ask for the picture by item id only, which can't tell bike sizes apart: fix the slot's image.</summary>
        public static void ItemUIPostfix(BasicItemUI __instance)
        {
            try
            {
                var d = __instance?.itemdata;
                if (d == null || d.itemId != BikeId) return;
                var img = __instance.iconImage;
                if (img == null) return;
                var s = Sprites.Bike(ItemManager.instance, Bikes.ParseSize(d.GetProperty(PropSize)));
                if (s != null && (img.sprite == null || img.sprite.Pointer != s.Pointer)) img.sprite = s;
            }
            catch { }
        }

        /// <summary>The ghost picture while placing a folded bike.</summary>
        public static void DeploySpritePostfix(DeployableItem __instance, ref Sprite __result)
        {
            try
            {
                var d = __instance?.itemData;
                if (d == null || d.itemId != BikeId) return;
                var s = Sprites.Bike(ItemManager.instance, Bikes.ParseSize(d.GetProperty(PropSize)));
                if (s != null) __result = s;
            }
            catch { }
        }

        public static bool NamePrefix(ItemAttr __instance, ref string __result)
        {
            int id = __instance.itemId;
            if (id == AFrameId) { __result = AFrameName; return false; }
            if (id == BikeId) { __result = BikeName; return false; }
            return true;
        }

        public static bool DescPrefix(ItemAttr __instance, ref string __result)
        {
            int id = __instance.itemId;
            if (id == AFrameId) { __result = AFrameDesc; return false; }
            if (id == BikeId) { __result = BikeDesc; return false; }
            return true;
        }

        public static void ItemDataNamePostfix(ItemData __instance, ref string __result)
        {
            try
            {
                if (__instance == null || __instance.itemId != BikeId) return;
                string size = SizeLabel(Bikes.ParseSize(__instance.GetProperty(PropSize)));
                string custom = __instance.GetProperty(PropName);
                __result = string.IsNullOrEmpty(custom) ? $"{BikeName} ({size})" : $"{BikeName} \"{custom}\" ({size})";
            }
            catch { }
        }

        public static void UnlockPrefix(ref int __0)
        {
            if (__0 == AFrameId) __0 = TowHookId;          // same research/manual as the Tow Hitch
        }

        // ------------------------------------------------------------------ keep mod items out of loot / shops

        private static bool Ours(ItemAttr a)
        {
            try { return a != null && (a.itemId == AFrameId || a.itemId == BikeId); } catch { return false; }
        }

        private static void StripOurs(Il2Gen.List<ItemAttr> list)
        {
            if (list == null) return;
            for (int i = list.Count - 1; i >= 0; i--) if (Ours(list[i])) list.RemoveAt(i);
        }

        public static void EligibleLootPostfix(Il2Gen.List<ItemAttr> __result) { try { StripOurs(__result); } catch { } }

        public static void PickWeightedPrefix(Il2Gen.IList<ItemAttr> candidates)
        {
            try { StripOurs(candidates?.TryCast<Il2Gen.List<ItemAttr>>()); } catch { }
        }

        public static void RandomAttrPostfix(ItemManager __instance, ref ItemAttr __result)
        {
            try { for (int i = 0; i < 8 && Ours(__result); i++) __result = __instance.GetRandomItemAttr(); } catch { }
        }

        /// <summary>The wiki lists "random loot" sources by item type; ours never drop, so clear those lines.</summary>
        public static void CodexBuildPostfix()
        {
            try
            {
                foreach (var id in new[] { AFrameId, BikeId })
                {
                    var e = ItemCodexIndex.Find(id);
                    if (e?.randoms != null) e.randoms.Clear();
                }
            }
            catch (Exception e) { Plugin.L.LogWarning("Codex cleanup: " + e.Message); }
        }

        internal static string SizeLabel(int size) => size switch { 0 => "Small", 2 => "Large", _ => "Medium" };
    }
}
