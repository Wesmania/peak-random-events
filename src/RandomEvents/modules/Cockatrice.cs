using HarmonyLib;
using UnityEngine;

using System.Collections;
using Newtonsoft.Json.Linq;
using pworld.Scripts.Extensions;
using System;
using Photon.Pun;
using System.Collections.Generic;
using System.Linq;

namespace RandomEvents;

public class CockatricePatch
{
    public static bool enabled = false;
}

public class CockatriceChecks : MonoBehaviour
{
    static bool started = false;
    // Has to be at least 1%, pertify is tracked as 0-100 int
    static float petrify_amount = 1.0f / 100.0f;

    static HashSet<int> whoLookedAtMe = new();

    static bool IsCharacterLookingAtMe(Character c)
    {
        var me = Character.localCharacter;
        var their_head = c.Head;
        var their_look_direction = c.data.lookDirection;
        var ray = new Ray(their_head, their_look_direction);
        bool flag = PExt.Raycast(ray, out RaycastHit hit, HelperFunctions.LayerType.AllPhysical.ToLayerMask(), drawDebug: 1.0f);
        return me.refs.ragdoll.colliderList.Contains(hit.collider);
    }
    public void RunCockatriceChecks()
    {
        static IEnumerator DoCockatriceChecks() {
            if (started) {
                yield break;
            }
            started = true;
            while (true)
            {
                yield return new WaitForSeconds(1.0f);
                if (!CockatricePatch.enabled) continue;
                HashSet<int> whoLooksAtMe = [];
                foreach (var player in Character.AllCharacters)
                {
                    if (player.IsLocal) continue;
                    if (IsCharacterLookingAtMe(player))
                    {
                        whoLooksAtMe.Add(player.photonView.ViewID);
                    }
                }
                // Only trigger if someone has been looking at the player for 1 second
                if (whoLooksAtMe.Intersect(whoLookedAtMe).Any()) {
                    Character.localCharacter.refs.afflictions.AddStatus(CharacterAfflictions.STATUSTYPE.Petrify, petrify_amount);
                    continue;
                }
                whoLookedAtMe = whoLooksAtMe;
            }
        }
        StartCoroutine(DoCockatriceChecks());
    }
}

public class FabricSoftenerItem
{
    // TODO figure out to to make sports drink have 3 uses
    private static string name = "Cure-All";
    private static ushort id = 24;
    //private static string name = "Sports Drink";
    //private static ushort id = 71;

    public static void GiveEveryoneFabricSoftener()
    {
        foreach (var player in Character.AllCharacters)
        {
            var p = player.player;
            ItemInstanceData d = new(Guid.NewGuid());

            // Infinite uses
            var k = d.RegisterNewEntry<OptionableIntItemData>(DataEntryKey.ItemUses);
            k.HasData = true;
            k.Value = 3;
            GiveItem.Do(player, id, name, d, 0);
        }
    }
}
[HarmonyPatch(typeof(Item), "FinishCastPrimary")]
public class FabricSoftenerItemApply
{
    public static void Postfix(Item __instance)
    {
        var name = __instance.GetItemName();
        if (name == "Fabric softener")
        {
            Character.localCharacter.refs.afflictions.SubtractStatus(CharacterAfflictions.STATUSTYPE.Petrify, 0.25f);
        }
    }
}

[HarmonyPatch(typeof(Character), "GetFedItemRPC")]
public class FabricSoftenerItemGetApplied
{
    public static void Postfix(Character __instance, int itemPhotonID)
    {
        var i = __instance;
        if (!i.photonView.IsMine)
        {
            return;
        }

        PhotonView photonView = PhotonView.Find(itemPhotonID);
        if (photonView == null)
        {
            return;
        }

        Item item = photonView?.GetComponent<Item>();
        if (item == null) return;
        var name = item.GetName();
        if (name == "Fabric softener")
        {
            Character.localCharacter.refs.afflictions.SubtractStatus(CharacterAfflictions.STATUSTYPE.Petrify, 0.25f);
        }
    }
}

public class CockatriceEvent : IEvent
{
    public void Disable(EventInterface eintf)
    {
        CockatricePatch.enabled = false;
    }

    public void Enable(EventInterface eintf)
    {
        CockatricePatch.enabled = true;
        GlobalBehaviours.cockatrice_checks?.RunCockatriceChecks();
        FabricSoftenerItem.GiveEveryoneFabricSoftener();
        eintf.AddEnableLine(new NiceText
        {
            s = "All players are half-cockatrices.",
            c = Color.red,
        });
        eintf.AddEnableLine(new NiceText
        {
            s = "Everyone gets a fabric softener.",
            c = Color.green,
        });
    }

    public JObject to_json()
    {
        return [];
    }
    public static IEventFactory factory()
    {
        return new IEventFactory
        {
            New = _ => new CockatriceEvent(),
            FromJson = _ => new CockatriceEvent(),
        };
    }
}