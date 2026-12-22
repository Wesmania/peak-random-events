using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Photon.Pun;
using pworld.Scripts.Extensions;
using Sirenix.OdinInspector;
using UnityEngine;
using Zorro.Core;

namespace RandomEvents;

class SuperWarpShroom
{
    public static String item_name = "WarpFungus";
    public static ushort item_id = 181;
    public static bool enabled = false;

    public static void GiveEveryoneShroom()
    {
        foreach (var player in Character.AllCharacters)
        {
            var p = player.player;
            ItemInstanceData d = new(Guid.NewGuid());
            GiveItem.Do(player, item_id, item_name, d);
        }
    }
    // Called by master.
}

public class GiveWarpShroom : MonoBehaviour
{
    public void GiveReplacementShroom(Character c)
    {
        IEnumerator DoGiveReplacementShroom(Character c)
        {
            yield return new WaitForSeconds(0.2f);
            GiveItem.Do(c, SuperWarpShroom.item_id, SuperWarpShroom.item_name, new ItemInstanceData(Guid.NewGuid()));
        }
        StartCoroutine(DoGiveReplacementShroom(c));
    }
}

[HarmonyPatch(typeof(Peak.WarpOnThrow), "OnCollisionEnter")]
public class WarpShroomThrowPatch
{
    public static bool maybe_warp = false;
    public static void Prefix(Peak.WarpOnThrow __instance, Collision collision)
    {
        var i = __instance;
        if (i.warped || i.item.itemState != ItemState.Ground || !i.photonView.IsMine || !i.item.lastThrownCharacter)
        {
            return;
        }
        maybe_warp = true;
    }
    public static void Postfix(Peak.WarpOnThrow __instance, Collision collision) {
        if (!maybe_warp || !__instance.warped) return;
        maybe_warp = false;
        var obj = __instance.item;
        if (!SuperWarpShroom.enabled) return;
        if (obj.itemID != SuperWarpShroom.item_id) return;
        GlobalBehaviours.give_warp_shroom?.GiveReplacementShroom(obj.lastThrownCharacter);
        obj.lastThrownCharacter.Fall(1);

    }
}

[HarmonyPatch(typeof(Character), "UseStamina")]
public class CharacterUseStaminaPatch2
{

    private static void Prefix(Character __instance, ref float usage, bool useBonusStamina)
    {
        if (SuperWarpShroom.enabled)
        {
            usage *= 2.0f;
        }
    }
}
public class SuperWarpShroomEvent : IEvent
{
    public void Disable(EventInterface eintf)
    {
        SuperWarpShroom.enabled = false;
    }

    public void Enable(EventInterface eintf)
    {
        eintf.AddEnableLine(new NiceText()
        {
            s = "Infinite warp fungi.",
            c = Color.green,
        });
        eintf.AddEnableLine(new NiceText()
        {
            s = "Climbing costs much more stamina.",
            c = Color.red,
        });
        eintf.AddEnableLine(new NiceText()
        {
            s = "Warping is disorienting.",
            c = Color.red,
        });
        SuperWarpShroom.enabled = true;
    }

    public void LateEnable(EventInterface eintf)
    {
        if (Messages.IsMaster())
        {
            SuperWarpShroom.GiveEveryoneShroom();
        }
    }

    public JObject to_json()
    {
        return [];
    }
    public static IEventFactory factory()
    {
        return new IEventFactory
        {
            New = _ => new SuperWarpShroomEvent(),
            FromJson = _ => new SuperWarpShroomEvent(),
        };
    }
    public HashSet<AllEvents> ExcludeEvents()
    {
        return
        [
            AllEvents.SUPER_RESCUE_HOOKS
        ];
    }
}