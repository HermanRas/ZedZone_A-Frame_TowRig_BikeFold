using System;
using System.Collections.Generic;
using System.Text;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace TowAndBike
{
    /// <summary>F8: dump what the mod sees, so geometry/keys can be tuned from a real log.</summary>
    internal static class Diag
    {
        internal static void Dump()
        {
            var sb = new StringBuilder("\n===== Tow&Bike diagnostics =====\n");
            var player = Plugin.Player();
            Vector2 pp = player != null ? (Vector2)player.transform.position : Vector2.zero;
            sb.AppendLine($"player at {pp}; items: aframe={(Items.AFrameAttr != null)} bike={(Items.BikeAttr != null)} towHookId={Items.TowHookId}");

            foreach (var v in Towing.LiveVehicles())
            {
                float d = Vector2.Distance(pp, v.transform.position);
                if (d > 40f) continue;
                try
                {
                    var mods = new List<string>();
                    var md = v.vehicleData?.mods;
                    if (md != null) for (int i = 0; i < md.Count; i++) if (md[i] != null) mods.Add($"{md[i].Slot}:{md[i].itemId}");
                    var rb = Towing.Rb(v);
                    string axles = "?";
                    try { axles = v.TryGetAxleLocalX(out float fx, out float rx) ? $"{fx:0.00}/{rx:0.00}" : "n/a"; } catch { }
                    string cap = "none";
                    try { var c = v.vehicleCollider2D; if (c != null) cap = $"{c.size} dir={c.direction} off={c.offset} on='{c.gameObject.name}'"; } catch { }
                    var vd = v.vehicleData;
                    sb.AppendLine($"- {Towing.Describe(v)} id={vd?.vehicleId} dist={d:0.0} trailer={v.isTrailer} provides={v.hitchProvides}/{v.GetHitchProvided()} " +
                                  $"accepts={v.hitchAccepts} hitchLocal={v.hitchPointLocal} hitchWorld->rbLocal={Towing.ToLocal(v, v.HitchWorldPoint)} " +
                                  $"modBaseHitch={v.modBaseHitchPoint}/{v.modBaseHitchPointSaved} towHookMod={v.HasTowHookMod()} aframe={Towing.HasAFrame(v)} " +
                                  $"towing={v.IsTowing} towed={v.IsTowed} guid={vd?.guid} hitchedTo={vd?.hitchedToGuid} hitchedTrailer={vd?.hitchedTrailerGuid}\n" +
                                  $"    front={Towing.Extent(v, +1):0.00} rear={Towing.Extent(v, -1):0.00} size={v.vehicleSize} mass={Towing.Mass(v):0} axles(f/r)={axles} capsule={cap} " +
                                  $"rb={(rb != null ? $"'{rb.gameObject.name}' pos={rb.position} rot={rb.rotation:0.0}" : "none")} " +
                                  $"root pos={(Vector2)v.transform.position} rotZ={v.transform.eulerAngles.z:0.0} scale={v.transform.lossyScale} mods=[{string.Join(",", mods)}]");
                }
                catch (Exception e) { sb.AppendLine($"- {v.name}: {e.Message}"); }
            }

            try
            {
                foreach (var o in UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<BicycleController>()))
                {
                    var b = o.TryCast<BicycleController>();
                    if (b == null) continue;
                    float d = Vector2.Distance(pp, b.transform.position);
                    if (d > 20f) continue;
                    var cargo = b.Data?.inventoryData?.itemList;
                    sb.AppendLine($"- bike dist={d:0.0} state={b.State} size={b.Data?.size} name='{b.Data?.customName}' cargo={(cargo == null ? 0 : cargo.Count)} label='{b.InteractionLabel}'");
                }
            }
            catch (Exception e) { sb.AppendLine("bikes: " + e.Message); }

            try
            {
                var names = new HashSet<string>();
                var list = InteractManager.instance?.interactObjectDataList;
                if (list != null)
                    for (int i = 0; i < list.Count && names.Count < 60; i++)
                    {
                        var dl = list[i]?.interactDataList;
                        if (dl == null) continue;
                        for (int j = 0; j < dl.Count; j++)
                            if (dl[j] != null) names.Add($"{dl[j].interactButtonName}='{dl[j].interactStr}'");
                    }
                sb.AppendLine("interact options: " + string.Join(" | ", names));
            }
            catch (Exception e) { sb.AppendLine("interact: " + e.Message); }

            Plugin.L.LogInfo(sb.ToString());
            Plugin.Say("Diagnostics written to BepInEx\\LogOutput.log");
            try { Bikes.CaptureIconFromNearest(); } catch (Exception e) { Plugin.L.LogWarning("Icon capture: " + e.Message); }
        }
    }
}
