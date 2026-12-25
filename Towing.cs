using System;
using System.Collections.Generic;
using UnityEngine;

namespace TowAndBike
{
    /// <summary>
    /// The A-frame goes in the TOW VEHICLE's Tow Hitch slot (e.g. the RV). That vehicle then provides a Ball hitch and
    /// may tow any ordinary car by its nose: the car is temporarily configured as a "trailer" whose coupler sits just in
    /// front of its bumper. The game's own hitch system (joints, towing physics, save/load of the link) does the rest.
    /// All geometry is in the vehicle's Rigidbody2D frame (the frame the hitch joints use); vehicle forward = local +X.
    /// </summary>
    internal static class Towing
    {
        private sealed class SavedCar { public BasicVehicle Car; public VehicleHitchClass Accepts; public Vector2 Point; public float Touched; }
        private sealed class SavedTractor { public BasicVehicle Tractor; public Vector2 Point; }
        private static readonly Dictionary<IntPtr, SavedCar> Cars = new Dictionary<IntPtr, SavedCar>();
        private static readonly Dictionary<IntPtr, SavedTractor> Tractors = new Dictionary<IntPtr, SavedTractor>();

        internal static bool HasAFrame(BasicVehicle v)
        {
            try
            {
                if (v == null) return false;
                var d = v.vehicleData;
                if (d == null || d.mods == null) return false;
                for (int i = 0; i < d.mods.Count; i++)
                {
                    var m = d.mods[i];
                    if (m != null && m.itemId == Items.AFrameId) return true;
                }
            }
            catch { }
            return false;
        }

        private static bool Same(BasicVehicle a, BasicVehicle b) => a != null && b != null && a.Pointer == b.Pointer;

        // ------------------------------------------------------------------ hooks

        public static void SlotPostfix(int itemId, ref VehicleModSlot slot, ref bool __result)
        {
            if (itemId == Items.AFrameId) { slot = VehicleModSlot.TowHook; __result = true; }
        }

        public static void HasTowHookPostfix(BasicVehicle __instance, ref bool __result)
        {
            if (!__result && HasAFrame(__instance)) __result = true;            // the A-frame is a (better) tow hitch
        }

        public static void HitchProvidedPostfix(BasicVehicle __instance, ref VehicleHitchClass __result)
        {
            if (HasAFrame(__instance)) __result |= VehicleHitchClass.Ball;
        }

        public static void CanTowPrefix(BasicVehicle __instance, BasicVehicle trailer)
        {
            try { if (HasAFrame(__instance)) EnsureTractor(__instance); } catch { }
        }

        public static void CanTowPostfix(BasicVehicle __instance, BasicVehicle trailer, ref bool __result)
        {
            try
            {
                if (__result || trailer == null || __instance == null || Same(__instance, trailer)) return;
                if (!HasAFrame(__instance) || !Cars.ContainsKey(trailer.Pointer)) return;   // only cars we prepared
                if (__instance.IsTowing && !Same(__instance.towedTrailer, trailer)) return;
                if (trailer.IsTowed && !Same(trailer.towedBy, __instance)) return;
                if (trailer.IsTowing) return;
                if (!trailer.IsTowed && !LightEnough(__instance, trailer)) return;   // never break an existing link
                __result = true;
            }
            catch { }
        }

        public static void RestoreLinkToPrefix(BasicVehicle __instance, BasicVehicle trailer)
        {
            try
            {
                if (!HasAFrame(__instance)) return;
                EnsureTractor(__instance);
                if (trailer != null && !trailer.isTrailer) Configure(trailer);
            }
            catch { }
        }

        public static void RestoreOnInitPrefix(BasicVehicle __instance)
        {
            try
            {
                var d = __instance.vehicleData;
                if (d == null) return;
                // A non-trailer car that is saved as hitched to something can only be one of ours.
                if (!__instance.isTrailer && d.hitchedToGuid != 0) Configure(__instance);
                if (HasAFrame(__instance))
                {
                    EnsureTractor(__instance);
                    if (d.hitchedTrailerGuid != 0)
                    {
                        var t = BasicVehicle.FindLiveByGuid(d.hitchedTrailerGuid);
                        if (t != null && !t.isTrailer) Configure(t);
                    }
                }
            }
            catch { }
        }

        // ------------------------------------------------------------------ frames & geometry

        internal static Rigidbody2D Rb(BasicVehicle v)
        {
            try { var rb = v.m_rigidbody; if (rb != null) return rb; } catch { }
            try { return v.GetComponent<Rigidbody2D>(); } catch { return null; }
        }

        internal static Vector2 ToLocal(BasicVehicle v, Vector2 world)
        {
            var rb = Rb(v);
            return rb != null ? rb.GetPoint(world) : (Vector2)v.transform.InverseTransformPoint(world);
        }

        internal static Vector2 ToWorld(BasicVehicle v, Vector2 local)
        {
            var rb = Rb(v);
            return rb != null ? rb.GetRelativePoint(local) : (Vector2)v.transform.TransformPoint(local);
        }

        /// <summary>How far the body reaches along local +X (sign=+1, front) or -X (sign=-1, rear).</summary>
        internal static float Extent(BasicVehicle v, int sign)
        {
            float best = 0f;
            try
            {
                var cols = new List<Collider2D>();
                try { if (v.vehicleCollider2D != null) cols.Add(v.vehicleCollider2D); } catch { }
                try { foreach (var c in v.GetComponentsInChildren<Collider2D>()) if (c != null && !c.isTrigger) cols.Add(c); } catch { }
                foreach (var col in cols)
                {
                    var ct = col.transform;
                    void Consider(Vector2 p)
                    {
                        float along = ToLocal(v, ct.TransformPoint(p)).x * sign;
                        if (along > best) best = along;
                    }
                    var cap = col.TryCast<CapsuleCollider2D>();
                    if (cap != null)
                    {
                        Vector2 o = cap.offset, h = cap.size * 0.5f;
                        Consider(o + new Vector2(h.x, 0)); Consider(o - new Vector2(h.x, 0));
                        Consider(o + new Vector2(0, h.y)); Consider(o - new Vector2(0, h.y));
                        continue;
                    }
                    var box = col.TryCast<BoxCollider2D>();
                    if (box != null)
                    {
                        Vector2 o = box.offset, h = box.size * 0.5f;
                        Consider(o + new Vector2(h.x, h.y)); Consider(o + new Vector2(-h.x, h.y));
                        Consider(o + new Vector2(h.x, -h.y)); Consider(o + new Vector2(-h.x, -h.y));
                        continue;
                    }
                    var poly = col.TryCast<PolygonCollider2D>();
                    if (poly != null)
                    {
                        var pts = poly.points;
                        for (int i = 0; i < pts.Length; i++) Consider(pts[i] + poly.offset);
                        continue;
                    }
                    var circ = col.TryCast<CircleCollider2D>();
                    if (circ != null)
                    {
                        Vector2 o = circ.offset; float r = circ.radius;
                        Consider(o + new Vector2(r, 0)); Consider(o - new Vector2(r, 0));
                        Consider(o + new Vector2(0, r)); Consider(o - new Vector2(0, r));
                    }
                }
            }
            catch (Exception e) { Plugin.L.LogWarning("Extent: " + e.Message); }
            if (best > 0.3f) return best;
            try { float half = Mathf.Max(v.vehicleSize.x, v.vehicleSize.y) * 0.5f; if (half > 0.3f) return half; } catch { }
            return 2f;
        }

        /// <summary>Tow-ball position (local) the A-frame gives a tractor that has no rear hitch point of its own.</summary>
        internal static void EnsureTractor(BasicVehicle t)
        {
            if (t == null || Tractors.ContainsKey(t.Pointer)) return;
            var saved = new SavedTractor { Tractor = t, Point = t.hitchPointLocal };
            Tractors[t.Pointer] = saved;
            if (saved.Point.x < -0.5f) return;                                  // already has a rear hitch: keep it
            t.hitchPointLocal = new Vector2(-(Extent(t, -1) + 0.2f), 0f);
            Plugin.L.LogInfo($"Tow vehicle {Describe(t)}: hitch point {saved.Point} -> {t.hitchPointLocal}");
        }

        private static Vector2 CarCouplerLocal(BasicVehicle car) =>
            car.isTrailer ? car.hitchPointLocal : new Vector2(Extent(car, +1) + Plugin.AFrameLength.Value, 0f);

        internal static void Configure(BasicVehicle car)
        {
            if (car == null || car.isTrailer) return;
            if (!Cars.TryGetValue(car.Pointer, out var s))
                Cars[car.Pointer] = s = new SavedCar { Car = car, Accepts = car.hitchAccepts, Point = car.hitchPointLocal };
            s.Touched = Time.unscaledTime;
            car.hitchAccepts = s.Accepts | VehicleHitchClass.Ball;
            car.hitchPointLocal = CarCouplerLocal(car);
        }

        /// <summary>Every couple of seconds: keep links configured, undo our changes where they are no longer needed.</summary>
        internal static void Scan()
        {
            float now = Time.unscaledTime;
            foreach (var v in LiveVehicles())
                if (HasAFrame(v)) EnsureTractor(v);

            List<IntPtr> drop = null;
            foreach (var kv in Tractors)
            {
                var t = kv.Value.Tractor;
                bool alive; try { alive = t != null && !t.WasCollected; } catch { alive = false; }
                if (!alive) { (drop ??= new List<IntPtr>()).Add(kv.Key); continue; }
                if (!HasAFrame(t) && !t.IsTowing)
                {
                    try { t.hitchPointLocal = kv.Value.Point; } catch { }
                    (drop ??= new List<IntPtr>()).Add(kv.Key);
                }
            }
            if (drop != null) { foreach (var p in drop) Tractors.Remove(p); drop = null; }

            foreach (var kv in Cars)
            {
                var s = kv.Value;
                bool alive; try { alive = s.Car != null && !s.Car.WasCollected; } catch { alive = false; }
                if (!alive) { (drop ??= new List<IntPtr>()).Add(kv.Key); continue; }
                bool linked = false;
                try { linked = s.Car.IsTowed || (s.Car.vehicleData != null && s.Car.vehicleData.hitchedToGuid != 0); } catch { }
                if (linked) { s.Touched = now; continue; }
                if (now - s.Touched < 5f) continue;
                try { s.Car.hitchAccepts = s.Accepts; s.Car.hitchPointLocal = s.Point; } catch { }
                (drop ??= new List<IntPtr>()).Add(kv.Key);
            }
            if (drop != null) foreach (var p in drop) Cars.Remove(p);
        }

        internal static List<BasicVehicle> LiveVehicles()
        {
            var list = new List<BasicVehicle>();
            try
            {
                var live = BasicVehicle.s_liveVehicles;
                if (live == null) return list;
                for (int i = 0; i < live.Count; i++)
                {
                    var v = live[i];
                    if (v != null && !v.WasCollected) list.Add(v);
                }
            }
            catch { }
            return list;
        }

        internal static string Describe(BasicVehicle v)
        {
            try { return $"'{v.GetDisplayName()}'({v.name})"; } catch { return v?.name ?? "null"; }
        }

        // ------------------------------------------------------------------ player action

        internal static void ToggleHitch()
        {
            var player = Plugin.Player();
            if (player == null) return;
            Vector2 pp = player.transform.position;
            var all = LiveVehicles();

            BasicVehicle tractor = null;
            float bestT = Plugin.CarSearchRange.Value;
            foreach (var v in all)
            {
                if (!HasAFrame(v)) continue;
                float d = Vector2.Distance(pp, v.transform.position);
                if (d < bestT) { bestT = d; tractor = v; }
            }
            if (tractor == null)
            {
                Plugin.Say("No vehicle with an A-Frame Tow Bar nearby. Fit it in the tow vehicle's Tow Hitch slot.");
                return;
            }

            if (tractor.IsTowing)
            {
                var towed = tractor.towedTrailer;
                try { tractor.UnhitchTrailer(true); } catch (Exception e) { Plugin.L.LogError("Unhitch: " + e); }
                Plugin.Say(tractor.IsTowing ? "Could not uncouple. Stop the vehicle first." : $"Uncoupled {Name(towed)}.");
                return;
            }

            EnsureTractor(tractor);
            Vector2 ball = ToWorld(tractor, tractor.hitchPointLocal);

            BasicVehicle car = null;
            float best = float.MaxValue;
            foreach (var v in all)
            {
                if (Same(v, tractor) || v.IsTowed || v.IsTowing || HasAFrame(v)) continue;
                if (Vector2.Distance(ball, v.transform.position) > 20f) continue;
                if (v.isTrailer && (v.hitchAccepts & VehicleHitchClass.Ball) == 0) continue;
                float d = Vector2.Distance(ToWorld(v, CarCouplerLocal(v)), ball);
                if (d < best) { best = d; car = v; }
            }
            if (car == null) { Plugin.Say("No car behind the tow vehicle."); return; }
            if (!LightEnough(tractor, car))
            {
                Plugin.Say($"{Name(car)} ({Mass(car):0} kg) is too heavy for {Name(tractor)} ({Mass(tractor):0} kg) to tow.");
                return;
            }
            if (best > Plugin.HitchRange.Value)
            {
                Plugin.Say($"Reverse closer: {Name(car)}'s nose is {best:0.0} m from the tow bar (needs {Plugin.HitchRange.Value:0.0}).");
                Plugin.L.LogInfo($"Hitch too far: tractor={Describe(tractor)} ball={ball} car={Describe(car)} coupler={ToWorld(car, CarCouplerLocal(car))}");
                return;
            }

            Configure(car);
            bool ok = false;
            try { ok = tractor.HitchTrailer(car, true, true); }
            catch (Exception e) { Plugin.L.LogError("HitchTrailer: " + e); }
            Plugin.L.LogInfo($"Hitch attempt: tractor={Describe(tractor)} hitch={tractor.hitchPointLocal} car={Describe(car)} coupler={car.hitchPointLocal} " +
                             $"gap={best:0.00} ok={ok} towed={car.IsTowed} canTow={SafeCanTow(tractor, car)}");
            Plugin.Say(ok || car.IsTowed ? $"{Name(car)} coupled. Take corners wide!" : "Coupling failed. Press F8 and send the log.");
        }

        internal static float Mass(BasicVehicle v)
        {
            try { if (v.vehicleMass > 0f) return v.vehicleMass; } catch { }
            try { var rb = Rb(v); if (rb != null) return rb.mass; } catch { }
            return 0f;
        }

        /// <summary>A vehicle may only tow something lighter than itself (scaled by the configurable ratio).</summary>
        internal static bool LightEnough(BasicVehicle tractor, BasicVehicle car)
        {
            float t = Mass(tractor), c = Mass(car);
            if (t <= 0f || c <= 0f) return true;   // unknown weight: don't block
            return c < t * Plugin.MaxTowRatio.Value;
        }

        private static string Name(BasicVehicle v)
        {
            try { var n = v?.GetDisplayName(); return string.IsNullOrEmpty(n) ? "the car" : n; } catch { return "the car"; }
        }

        private static string SafeCanTow(BasicVehicle t, BasicVehicle c)
        {
            try { return t.CanTow(c).ToString(); } catch (Exception e) { return "err:" + e.Message; }
        }
    }
}
