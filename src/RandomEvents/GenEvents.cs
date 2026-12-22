using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Photon.Pun;
using pworld.Scripts.Extensions;
using Sirenix.Utilities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RandomEvents;

// Game does not define Caldera in its Biome enum. WTF!?
public enum OurBiome
{
    Shore = 0,
    Tropics = 1,
    Roots = 2,
    Alpine = 3,
    Mesa = 4,
    Caldera = 5,
    Kiln = 6,
    Peak = 7,
    Gloom = 8,
    Fortress = 9,
}

public struct IEventFactory
{
    // NOTE: this factory should NOT activate the event. Events will be created and discarded at random selection.
    public Func<OurBiome, IEvent> New;
    public Func<JObject, IEvent> FromJson;
}

public enum AllEvents
{
    GREAT_MAGICIAN = 1,
    EMISSIONS = 2,
    CURSE_DAMAGE = 3,
    FREE_BALLOON = 4,
    NO_SCUTTLING = 5,
    SUPER_RESCUE_HOOKS = 6,
    DOOM_MODE = 7,
    FROSTBITE = 8,
    BOUNCY = 9,
    ALL_SHROOMS = 10,
    RAMADAN = 11,
    PUNCH = 12,
    MEGABOOST = 13,
    NON_AMBITURNER = 14,
    GRAB_PINGS = 15,
    HEAVY_DUTY = 16,
    HUGS = 17,
    PLAYER_ROPE = 18,
    COCKATRICE = 19,
    SUPER_WARP_SHROOM = 20,
    ANTIGRAV = 21,
};

public static class BiomeConv
{
    public static OurBiome FromSegmentBiome(Segment s, Biome.BiomeType b)
    {
        switch (s)
        {
            case Segment.Caldera:
		if (b == Biome.BiomeType.Swamp) return OurBiome.Gloom;
                return OurBiome.Caldera;
            case Segment.TheKiln:
		if (b == Biome.BiomeType.Temple) return OurBiome.Fortress;
                return OurBiome.Kiln;
            case Segment.Peak:
		return OurBiome.Peak;
            case Segment.Tropics:
                if (b == Biome.BiomeType.Roots) return OurBiome.Roots;
                else return OurBiome.Tropics;
            case Segment.Alpine:
                if (b == Biome.BiomeType.Alpine) return OurBiome.Alpine;
                else return OurBiome.Mesa;
            case Segment.Beach:
            default:
                return OurBiome.Shore;
        }
    }
}
public interface IEvent
{
    public JObject to_json();

    // Both these functions are called.
    // * LateEnable is guaranteed to be called while the map is loaded.
    // * Enable is called before map is loaded once, on Shore.
    public void Enable(EventInterface eintf);

    public void LateEnable(EventInterface eintf)
    {
    }
    public void Disable(EventInterface eintf);
    public HashSet<OurBiome> ZoneLimit()
    {
        return [];
    }
    public HashSet<AllEvents> ExcludeEvents()
    {
        return [];
    }
    public static Dictionary<AllEvents, IEventFactory> all_events = new()
    {
        { AllEvents.GREAT_MAGICIAN, GreatMagicianEvent.factory() },
        { AllEvents.EMISSIONS, HeatEmissionEvent.factory() },
        { AllEvents.CURSE_DAMAGE, CurseDamageEvent.factory() },
        { AllEvents.FREE_BALLOON, FreeBalloonEvent.factory() },
        { AllEvents.NO_SCUTTLING, NoScuttlingEvent.factory() },
        { AllEvents.SUPER_RESCUE_HOOKS, SuperRescueHookEvent.factory() },
        { AllEvents.DOOM_MODE, DoomModeEvent.factory() },
        { AllEvents.FROSTBITE, FrostbiteEvent.factory() },
        { AllEvents.BOUNCY, BouncyEvent.factory() },
        { AllEvents.ALL_SHROOMS, AllShroomsEvent.factory() },
        { AllEvents.RAMADAN, RamadanEvent.factory() },
        { AllEvents.PUNCH, SlapEvent.factory() },
        { AllEvents.MEGABOOST, MegaboostEvent.factory() },
        { AllEvents.NON_AMBITURNER, NonAmbiturnerEvent.factory() },
        { AllEvents.GRAB_PINGS, GrabPingsEvent.factory() },
        { AllEvents.HEAVY_DUTY, HeavyDutyEvent.factory() },
        { AllEvents.HUGS, HugsEvent.factory() },
        { AllEvents.PLAYER_ROPE, PlayerRopeEvent.factory() },
        { AllEvents.COCKATRICE, CockatriceEvent.factory() },
        { AllEvents.SUPER_WARP_SHROOM, SuperWarpShroomEvent.factory() },
        { AllEvents.ANTIGRAV, AntigravEvent.factory() },
    };
}
public struct EnableMessage
{
    public Dictionary<AllEvents, JObject> events;
    public bool is_first;
}

public class LateEventCaller : MonoBehaviour
{
    public void LoadEvents(List<IEvent> events, EventInterface eintf, float delay)
    {
        StartCoroutine(DoLoadEvents(events, eintf, delay));
    }
    IEnumerator DoLoadEvents(List<IEvent> events, EventInterface eintf, float delay)
    {
        yield return new WaitForSeconds(delay);
        foreach (var e in events)
        {
            e.LateEnable(eintf);
        }
    }

    // Piggyback some utilities.
    public void PhotonDestroyDelayed(GameObject o, float d)
    {
        StartCoroutine(DoPhotonDestroyDelayed(o, d));
    }
    IEnumerator DoPhotonDestroyDelayed(GameObject o, float d)
    {
        yield return new WaitForSeconds(d);
        PhotonNetwork.Destroy(o);
    }
}

public class PickEvents
{
    List<IEvent> events = [];
    List<AllEvents> previous_biome_events = [];
    public bool is_first = true;

    // Unless we calculated the first events of the run, do not calculate new ones.
    // Fixes unintentional mod enabling when in a vanilla game a modded host takes over.
    // FIXME: reset this value when leaving the game.
    static bool first_event_received = false;

    // For testing events
    private AllEvents? OverrideEvent()
    {
        return null;
    }
    public String? PickNewEvents(bool is_first, OurBiome biome, int event_count)
    {
        if (!Messages.IsMaster()) return null;
        if (!is_first && !first_event_received) return null;

        var all_e = Enum.GetValues(typeof(AllEvents)).Cast<AllEvents>().ToList();
        var oe = OverrideEvent();
        if (oe.HasValue)
        {
            all_e[0] = oe.Value;
            event_count = 1;
        }

        // Select all candidates first.
        var all = all_e.Select(e => (id: e, e: IEvent.all_events[e].New(biome)))
                        .Where(e => e.e.ZoneLimit().Count == 0 || e.e.ZoneLimit().Contains(biome)).ToList();
        if (!oe.HasValue)
        {
            all.Shuffle();
            // Put events from previous biome at the end of the list.
            var prev = all.Where(e => previous_biome_events.Contains(e.id)).ToList();
            var rest = all.Where(e => !previous_biome_events.Contains(e.id)).ToList();
            all = [.. rest, .. prev];
        }

        // Now filter conflicting candidates, in order.
        HashSet<AllEvents> excludes = [];
        HashSet<AllEvents> already_selected = [];
        var cands = all.Where(e =>
                        {
                            // Previous ones on the list conflict with it.
                            if (excludes.Contains(e.id)) return false;

                            var new_excludes = e.e.ExcludeEvents();
                            // This one has no conflicts.
                            if (!new_excludes.Any())
                            {
                                already_selected.Add(e.id);
                                return true;
                            }

                            // This one conflicts with previous ones on the list.
                            if (new_excludes!.Intersect(already_selected).Count() > 0) return false;

                            // No conflicts, expand excludes and select.
                            excludes.UnionWith(new_excludes);
                            already_selected.Add(e.id);
                            return true;
                        }).ToList();

        Dictionary<AllEvents, JObject> e = cands.Take(Math.Min(event_count, all.Count()))
                                              .Select(e => (id: e.id, json: e.e.to_json()))
                                              .ToDictionary(e => e.id, e => e.json);
        EnableMessage em = new()
        {
            events = e,
            is_first = is_first
        };
        return JsonConvert.SerializeObject(em);
    }
    public void UnloadEvents(EventInterface eintf)
    {
        foreach (var ev in events)
        {
            ev.Disable(eintf);
        }
        events = [];
    }
    public void LoadNewEvents(String s, EventInterface eintf)
    {
        // FIXME handle errors
        EnableMessage em = JsonConvert.DeserializeObject<EnableMessage>(s)!;

        if (em.is_first)
        {
            first_event_received = true;
        }

        is_first = em.is_first;
        eintf.is_first = is_first;
        events = em.events.Select(kv => IEvent.all_events[kv.Key].FromJson(kv.Value)).ToList();
        eintf.activeEvents = [.. em.events.Keys];
        previous_biome_events = eintf.activeEvents;
        foreach (var ev in events)
        {
            ev.Enable(eintf);
        }
        GlobalBehaviours.late_events!.LoadEvents(events, eintf, is_first ? 15f : 0f);
    }
}

