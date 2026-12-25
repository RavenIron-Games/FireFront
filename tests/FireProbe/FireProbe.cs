// Test only: watches FireFront 1.0.7 on a headless server whose world came with fires. For FIREPROBE_STAY seconds a made-up player stands at every
// fire (so they must burn on as before), then nobody does (so they must die out). Every 5,000th answer of the per-fire tally is held against a full count.
using System; using System.Collections; using System.Collections.Generic; using System.Reflection;
using BepInEx; using FireFront.Fire; using FireFront.Utils; using HarmonyLib; using UnityEngine;

[BepInPlugin("firefront.fireprobe", "FireProbe", "1.0.0")] [BepInDependency("com.raveniron.firefront")]
public class FireProbe : BaseUnityPlugin
{
    private const BindingFlags P = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo Cells = typeof(FireManager).GetField("_groundBurning", P), Burners = typeof(FireManager).GetField("_burning", P), Events = typeof(FireManager).GetField("_events", P), Alone = typeof(FireManager).GetField("_unattendedEvents", P);
    private static FieldInfo _cellEvent, _origin; private static long _asked, _checked, _wrong; private static bool _present; private static FireManager _fires;
    private float _zero, _next, _stay; private int _frames, _over50, _over80; private float _longest;
    private void Awake()
    {
        _stay = float.TryParse(Environment.GetEnvironmentVariable("FIREPROBE_STAY"), out float s) ? s : 90f; var h = new Harmony("firefront.fireprobe");
        h.Patch(typeof(FireManager).GetMethod("GroundCountForEvent", P), postfix: new HarmonyMethod(typeof(FireProbe), nameof(Counted)));
        h.Patch(typeof(ValheimBridge).GetMethod("CollectPaintCandidates"), postfix: new HarmonyMethod(typeof(FireProbe), nameof(Stand)));
    }
    private static void Counted(FireManager __instance, int eventId, int __result)
    {
        _fires = __instance; if (++_asked % 5000 != 0) return; int n = 0;
        foreach (object cell in ((IDictionary)Cells.GetValue(__instance)).Values) { _cellEvent ??= cell.GetType().GetField("EventId", P); if ((int)_cellEvent.GetValue(cell) == eventId) n++; }
        _checked++; if (n != __result) _wrong++;
    }
    private static void Stand(List<ValheimBridge.PaintCandidate> into)
    {
        if (!_present || _fires == null) return;
        foreach (object ev in ((IDictionary)Events.GetValue(_fires)).Values) { _origin ??= ev.GetType().GetField("Origin", P); into.Add(new ValheimBridge.PaintCandidate { PeerId = 1, Position = (Vector3)_origin.GetValue(ev) + new Vector3(50f, 0f, 50f) }); }
    }
    private void Update()
    {
        if (ZNet.instance == null || ZoneSystem.instance == null || !ZoneSystem.instance.LocationsGenerated) return;
        if (_fires == null) _fires = FindObjectOfType<FireManager>(); if (_fires == null || _fires.GroundBurningCount == 0 && _zero == 0f) return;
        float t = Time.realtimeSinceStartup; if (_zero == 0f) { _zero = t; _next = t + 15f; _present = true; Logger.LogMessage($"FIREPROBE start, a player at every fire for {_stay} s"); return; }
        float dt = Time.unscaledDeltaTime * 1000f; _frames++; if (dt > 50f) _over50++; if (dt > 80f) _over80++; if (dt > _longest) _longest = dt;
        if (_present && t - _zero > _stay) { _present = false; Logger.LogMessage("FIREPROBE the player is gone"); }
        if (t < _next) return; _next = t + 15f;
        Logger.LogMessage($"FIREPROBE {t - _zero:0} s player {(_present ? 1 : 0)} | fires {((ICollection)Events.GetValue(_fires)).Count} left alone {((HashSet<int>)Alone.GetValue(_fires)).Count} | cells {_fires.GroundBurningCount} burners {_fires.BurningCount} | frames {_frames}, over 50 ms {_over50}, over 80 ms {_over80}, longest {_longest:0} ms | tally asked {_asked}, checked {_checked}, wrong {_wrong}");
        _frames = _over50 = _over80 = 0; _longest = 0f;
    }
}
