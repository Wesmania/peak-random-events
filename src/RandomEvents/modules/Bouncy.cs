using HarmonyLib;
using UnityEngine;

using System.Collections;
using Newtonsoft.Json.Linq;

namespace RandomEvents;

// Pieces borrowed from CollisionModifier.

[HarmonyPatch(typeof(CharacterMovement), "Land")]
public class CharacterLandPatch
{
    public static bool enabled = false;
    private static bool nested = false;
    public static bool called_land = false;

    public static void DoBounce(CharacterMovement __instance) {
        var c = __instance.character;

        float num = 5000f;
        if ((bool)c.data.currentItem && c.data.currentItem.TryGetComponent<Parasol>(out var component) && component.isOpen)
        {
            num = 1000f;
        }

        if (c.data.fallSeconds > 0f || c.refs.afflictions.shouldPassOut)
        {
            num = 0f;
        }

        c.AddStamina(0.2f);

        var planeNormal = __instance.character.data.groundNormal;
        SmoothBounce b = __instance.GetComponent<SmoothBounce>() ?? __instance.gameObject.AddComponent<SmoothBounce>();
        b.StartCoroutine(b.BounceRoutine(num, c, planeNormal));
    }
    private static void Postfix(CharacterMovement __instance)
    {
        if (!enabled) return;
        if (nested) return;

        var c = __instance.character;
        if (c.data.sinceGrounded <= 0.5f) return;

        nested = true;
        if (CharacterLandPatch2.in_ground_checks)
        {
            called_land = true;
        }
        nested = false;
    }
}

[HarmonyPatch(typeof(CharacterMovement), "EvaluateGroundChecks")]
public class CharacterLandPatch2
{
    public static bool in_ground_checks = false;
    private static void Prefix(CharacterMovement __instance)
    {
        in_ground_checks = true;
    }
    private static void Postfix(CharacterMovement __instance)
    {
        // Have to run bounce here, ground normal is updated after land function is called
        in_ground_checks = false;
        if (CharacterLandPatch.called_land)
        {
            CharacterLandPatch.DoBounce(__instance);
        }
        CharacterLandPatch.called_land = false;
    }
}

public class SmoothBounce : MonoBehaviour
{
    public IEnumerator BounceRoutine(float knockback, Character character, Vector3 kb)
    {
        float t = 0f;
        while (t < 1f)
        {
            if (character.data.GetTargetRagdollControll() != 0.0f)
            {
                float num3 = knockback;
                character.AddForce(kb * num3 * (1f - t) * Time.fixedDeltaTime);
            }
            character.data.sinceGrounded = Mathf.Clamp(character.data.sinceGrounded, 0f, 0.5f);
            t += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
    }
}


public class BouncyEvent : IEvent
{
    public void Disable(EventInterface eintf)
    {
        CharacterLandPatch.enabled = false;
    }

    public void Enable(EventInterface eintf)
    {
        CharacterLandPatch.enabled = true;
        eintf.AddEnableLine("All scouts are bouncy.");
    }

    public JObject to_json()
    {
        return [];
    }
    public static IEventFactory factory()
    {
        return new IEventFactory
        {
            New = _ => new BouncyEvent(),
            FromJson = _ => new BouncyEvent(),
        };
    }
}