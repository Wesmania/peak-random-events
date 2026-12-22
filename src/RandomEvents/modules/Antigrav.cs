
using System.Collections.Generic;
using DG.Tweening;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Photon.Pun;
using pworld.Scripts.Extensions;
using RandomEvents;
using UnityEngine;

public class SpawnAntigravSpheres
{
    private static Campfire ClosestCampfire()
    {
        Campfire closest = Campfire.ALL_CAMPFIRES[0];
        foreach (var c in Campfire.ALL_CAMPFIRES)
        {
            if (Vector3.Distance(c.transform.position, Character.localCharacter.transform.position) < Vector3.Distance(c.transform.position, Character.localCharacter.transform.position))
            {
                closest = c;
            }
        }
        return closest;
    }
    private static Campfire? ClosestUnlitCampfire()
    {
        Campfire? closest = null;
        foreach (var c in Campfire.ALL_CAMPFIRES)
        {
            if (c._state != Campfire.FireState.Off) continue;
            if (closest == null) {
                closest = c;
                continue;
            }
            if (Vector3.Distance(c.transform.position, Character.localCharacter.transform.position) < Vector3.Distance(c.transform.position, Character.localCharacter.transform.position))
            {
                closest = c;
            }
        }
        return closest;
    }

    public static uint SPHERE_COUNT = 100;

    public static void Do()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        Plugin.Log.LogInfo("A");
        var current_campfire = ClosestCampfire();
        var next_campfire = ClosestUnlitCampfire();
        if (next_campfire == null) return;

        var p1 = current_campfire.transform.position;
        var p2 = next_campfire.transform.position;

        Vector3 start_point = p1;
        Vector3 end_point = p2;
        if (p1 == p2) {
            // Uh-oh!
            start_point = Character.localCharacter.transform.position;
            if (Vector3.Distance(start_point, p1) > Vector3.Distance(start_point, p2)) {
                end_point = p1;
            } else
            {
                end_point = p2;
            }
        }
        Plugin.Log.LogInfo("B");

        // Step 1: midpoint
        var midpoint = (start_point + end_point) / 2.0f;
        // Step 2: take vector perpendicular to line between campfires and sideways vector, pointing up
        var direction = (end_point - start_point);
        var perpendicular = Vector3.Cross(direction, Vector3.left).normalized;
        if (Vector3.Dot(perpendicular, Vector3.up) < 0)
        {
            perpendicular = -perpendicular;
        }
        // Step 3: move midpoint by one third of campfire distance in that direction
        var distance = Vector3.Distance(start_point, end_point);
        var spawn_position = midpoint + perpendicular * (distance / 3.0f);

        // Step 4: sideways line passing through the point
        var line_start = spawn_position - (distance / 6.0f) * Vector3.left;
        var line_end = spawn_position + (distance / 6.0f) * Vector3.left;

        Plugin.Log.LogInfo($"Player: {Character.localCharacter.transform.position}");
        Plugin.Log.LogInfo($"First campfire: {start_point}, next campfire {end_point}");
        Plugin.Log.LogInfo($"Midpoint: {midpoint}");
        Plugin.Log.LogInfo($"Above: {spawn_position}");
        Plugin.Log.LogInfo($"Line start: {line_start}, line end: {line_end}");

        for (int i = 0; i < SPHERE_COUNT; i++)
        {
            // Pick a random point along the line
            var t = Random.Range(0.0f, 1.0f);
            var point_on_line = Vector3.Lerp(line_start, line_end, t);

            Plugin.Log.LogInfo($"Line point: {point_on_line}");

            // Pick a random angle in vertical plane from one campfire to the other
            var d1 = start_point - spawn_position;
            var d2 = end_point - spawn_position;
            float angle = Mathf.Deg2Rad * Vector3.Angle(d1, d2);
            angle *= Random.Range(0.0f, 1.0f);
            var d3 = Vector3.RotateTowards(d1, d2, angle, 0.0f).normalized;

            Plugin.Log.LogInfo($"d1: {d1} d2: {d2} angle: {angle} d3: {d3}");

            // Send a ray.
            var ray = new Ray(point_on_line, d3);
            bool flag = PExt.Raycast(ray, out RaycastHit hit, HelperFunctions.LayerType.AllPhysicalExceptCharacter.ToLayerMask(), drawDebug: 1.0f);

            var hit_point = hit.point;
            // Send some more rays to hit things behind.
            ray = new Ray(hit_point, d3 * 20f);
            PExt.Raycast(ray, out hit, HelperFunctions.LayerType.AllPhysicalExceptCharacter.ToLayerMask(), drawDebug: 1.0f);
            var hit_point2 = hit.point;
            ray = new Ray(hit_point, d3 * 50f);
            PExt.Raycast(ray, out hit, HelperFunctions.LayerType.AllPhysicalExceptCharacter.ToLayerMask(), drawDebug: 1.0f);
            var hit_point3 = hit.point;
            ray = new Ray(hit_point, d3 * 80f);
            PExt.Raycast(ray, out hit, HelperFunctions.LayerType.AllPhysicalExceptCharacter.ToLayerMask(), drawDebug: 1.0f);
            var hit_point4 = hit.point;

            List<Vector3> hps = [hit_point, hit_point2, hit_point3, hit_point4];

            Vector3 tgt = Vector3.zero;
            // Pick a random point first, favouring first hits ones.
            foreach (Vector3 h in hps)
            {
                if (h == Vector3.zero) continue;
                if (Random.Range(0f, 1f) < 0.5f) continue;
                tgt = h;
                break;
            }
            // Pick any if we skipped all non-zeroes.
            foreach (Vector3 h in hps)
            {
                if (h == Vector3.zero) continue;
                tgt = h;
                break;
            }

            if (tgt == Vector3.zero) return;
            object[] args = [
                (object) "Random Events",
                (object) Random.onUnitSphere,
                (object) Random.Range(0.25f, 2.0f),
                (object) Random.Range(1f, 2.5f),
            ];
            var sphere = PhotonNetwork.Instantiate("AntiSphere_Projectile", hit_point, Quaternion.identity, 0, args);
        }
    }
}

public class AntigravDir: MonoBehaviour
{
    public float create_time = 0.0f;
    public Vector3 dir = Vector3.zero;
    public float size = 1.0f;
    public bool reached_size = false;
    public float strength = 1.0f;
}

[HarmonyPatch(typeof(PhotonNetwork), "NetworkInstantiate", [typeof(Photon.Pun.InstantiateParameters), typeof(bool), typeof(bool)])]
public static class CustomAntigrav
{
    public static void Postfix(Photon.Pun.InstantiateParameters parameters, bool roomObject, bool instantiateEvent, ref GameObject __result)
    {
        var _parameters = parameters;

        var name = AllBans.stripName(__result.name);
        if (name != "AntiSphere_Projectile") return;

        if (_parameters.data == null) return;
        if (_parameters.data.Length == 0) return;
        string s = (string)_parameters.data[0];
        if (s == null || s != "Random Events") return;

        Vector3 dir = (Vector3) _parameters.data[1];
        float size = (float) _parameters.data[2];
        float strength = (float) _parameters.data[3];

        var ball = __result.GetComponent<Peak.AntiSphere>();
        ball.lifetime = 1000f;
        ball.antiGravExitForce = 30f;
        Plugin.Log.LogInfo($"Current scale: ${ball.transform.localScale}");
        var ad = __result.AddComponent(typeof(AntigravDir)) as AntigravDir;
        ad?.dir = dir;
        ad?.size = size;
        ad?.strength = strength;
        ad?.create_time = Time.time;
    }
}

[HarmonyPatch(typeof(Peak.AntiSphere), "FixedUpdate")]
public static class AntisphereDirPatch
{
    public static void Postfix(Peak.AntiSphere __instance)
    {

        var i = __instance;
        Vector3 dir;
        float strength = 1.0f;
        if (i.TryGetComponent<AntigravDir>(out AntigravDir a))
        {
            dir = a.dir;
            strength = a.strength;
            // Hack in smooth scale transition.
            if (!a.reached_size && Time.time > a.create_time + 5.0f)
            {
                i.transform.DOScale(i.transform.localScale * a.size, Mathf.Min(5f)).SetEase(Ease.InCubic);
                a.reached_size = true;
            }
        } else {
            return;
        }
        // Repeat some if/else logic from original method
        for (int num = i.ACTIVE_CHARACTERS.Count - 1; num >= 0; num--)
        {
            Character character = i.ACTIVE_CHARACTERS[num];
            if (character == null || character.data == null || character.data.dead || character.data.isCarried)
            {
                continue;
            }
            else if (Vector3.Distance(i.transform.position, character.Center) > i.coll.radius * i.transform.lossyScale.x + 1f)
            {
                continue;
            }
            else
            {
                if (character.data.isClimbing) continue;
                else if (character.data.fallSeconds > 0f)
                {
                    // Reduce the original up force a bit
                    character.AddForce(Vector3.down * 0.5f * i.antiGravForceRagdoll);
                    character.AddForce(dir * i.antiGravForceRagdoll * strength);
                }
                else
                {
                    character.AddForce(Vector3.down * 0.5f * i.antiGravForceCurve.Evaluate(character.data.timeInAntigrav));
                    character.AddForce(dir * i.antiGravForceCurve.Evaluate(character.data.timeInAntigrav) * strength);
                }
            }
        }
    }
}


public class AntigravEvent : IEvent
{
    public void Disable(EventInterface eintf)
    {
    }

    public void Enable(EventInterface eintf)
    {
        eintf.AddEnableLine("Gravitational anomalies abound.");
    }

    public void LateEnable(EventInterface eintf)
    {
        SpawnAntigravSpheres.Do();
    }
    public JObject to_json()
    {
        return [];
    }
    public static IEventFactory factory()
    {
        return new IEventFactory
        {
            New = _ => new AntigravEvent(),
            FromJson = _ => new AntigravEvent(),
        };
    }
    public HashSet<OurBiome> ZoneLimit()
    {
        return [
            OurBiome.Shore,
            OurBiome.Tropics,
            OurBiome.Roots,
            OurBiome.Alpine,
            OurBiome.Mesa,
            OurBiome.Caldera,
            OurBiome.Gloom,
        ];
    }

}