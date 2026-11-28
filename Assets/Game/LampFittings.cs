using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// A lamp's fitting where LampPlaces hangs it: the opal globe in its brass gallery under
    /// a deckhead, or the caged well-glass fitting — standing out of a wall, or turned down
    /// from a deckhead. Its base, its glass and its guard are set down for good (Fittings);
    /// what glows of it — the globe, or the bulb — is a thing of its own under the lamp, so
    /// ShipLamps can light each as its room is lit.
    /// </summary>
    public static class LampFittings
    {
        public const string Globe = "deckhead_light";
        public const string Caged = "bulkhead_light";

        /// <summary>Hangs a lamp's fitting and gives what glows of it, or null where the lamp has none.</summary>
        public static Renderer? Hang(Fittings fittings, LampPlaces.Hung hung, Transform lamp)
        {
            string part = hung.Globe ? Globe : Caged;
            if (!hung.Fitted || !fittings.Kit.Has(part))
            {
                return null;
            }

            Finish glows = hung.Globe ? Finish.Opal : Finish.Glow;
            Vector3 mount = Axes.Point(hung.Mount);
            Vector3 outward = Axes.Point(hung.Out);

            // The globe hangs as it is modelled; the caged fitting stands out of its face — a
            // part's mesh has the wall it stands on behind it, toward +z —, its cable's way in
            // uppermost on a wall and toward her bow on a deckhead.
            Quaternion turn = hung.Globe
                ? Quaternion.identity
                : Quaternion.LookRotation(-outward, Mathf.Abs(outward.y) > 0.9f ? Vector3.forward : Vector3.up);
            bool inside = fittings.Inside(Axes.Point(hung.Light));
            fittings.Add(part, Matrix4x4.TRS(mount, turn, Vector3.one), inside, glows);

            GameObject made = fittings.Loose(part, lamp, "Glow", glows);
            made.transform.localPosition = mount - lamp.localPosition;
            made.transform.localRotation = turn;
            MeshRenderer glow = made.GetComponentInChildren<MeshRenderer>();
            glow.shadowCastingMode = ShadowCastingMode.Off;
            glow.transform.GetChild(0).GetComponent<MeshRenderer>().enabled = inside;
            return glow;
        }
    }
}
