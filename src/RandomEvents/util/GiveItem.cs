using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace RandomEvents;

public static class GiveItem
{
    public static byte CUSTOM_NAME_ID = 128;
    public static Dictionary<int, string> customItemNames = new()
    {
        {0, "Fabric softener"},
    };

    public static void Do(Character player, ushort item_id, string item_name, ItemInstanceData d, int? name = null)
    {
        var p = player.player;
        if (name != null)
        {
            var s = new IntItemData();
            s.Value = (int) name;
            d.data.Add((DataEntryKey) CUSTOM_NAME_ID, s);
        }
        ItemInstanceDataHandler.AddInstanceData(d);

        if (p.itemSlots.Any(s => s.IsEmpty()))
        {
            if (p.AddItem(item_id, d, out ItemSlot s))
            {
                return;
            }
        }
        // Otherwise, spawn it for the player.
        var pos = player.GetBodypart(BodypartType.Hip).transform;
        Vector3 spawnPos = pos.position + pos.forward * 0.6f;
        GameObject rh = PhotonNetwork.Instantiate("0_Items/" + item_name, spawnPos, Quaternion.identity, 0);
        var pv = rh.GetComponent<PhotonView>();
        pv.RPC("SetItemInstanceDataRPC", RpcTarget.All, d);
    }
}

[HarmonyPatch(typeof(Item), "GetItemName")]
class ItemNamePatch
{
    static void Postfix(Item __instance, ItemInstanceData data, ref string __result)
    {
        ItemInstanceData dd = data;
        if (dd == null) {
            dd = __instance.data;
        }
        if (dd == null) {
            return;
        }
        dd.TryGetDataEntry((DataEntryKey) GiveItem.CUSTOM_NAME_ID, out IntItemData d);
        if (d == null) {
            return;
        }
        __result = GiveItem.customItemNames[d.Value];
    }
}