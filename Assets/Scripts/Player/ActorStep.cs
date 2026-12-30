using UnityEngine;

namespace TimeClone.Player
{
    /// <summary>
    /// Step rules shared by the player and the clones, so a replayed step is judged exactly like the original one.
    /// </summary>
    public static class ActorStep
    {
        // Everything runs on the main thread, so one buffer serves every query without allocating.
        private static readonly Collider[] Hits = new Collider[32];
        private static readonly Vector3 RampHalfExtents = new Vector3(0.4f, 0.3f, 0.4f);

        /// <summary>World direction of an input: W = +Z, S = -Z, A = -X, D = +X.</summary>
        public static Vector3 ToWorldDirection(Vector2 input)
        {
            if (input == Vector2.up) return Vector3.forward;
            if (input == Vector2.down) return Vector3.back;
            if (input == Vector2.left) return Vector3.left;
            if (input == Vector2.right) return Vector3.right;
            return Vector3.zero;
        }

        /// <summary>Returns the box on the cell under <paramref name="position"/>, or null.</summary>
        public static PushableBox FindBox(Vector3 position, float centreY, Vector3 halfExtents)
        {
            return FindOnCell<PushableBox>(position, centreY, halfExtents, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Returns the ramp on the cell under <paramref name="position"/>, or null.</summary>
        public static RampTile FindRamp(Vector3 position, float groundFloorY)
        {
            return FindOnCell<RampTile>(position, groundFloorY + 0.2f, RampHalfExtents, QueryTriggerInteraction.Collide);
        }

        public static bool IsBlocked(Vector3 target, float verticalOffset, Vector3 halfExtents, LayerMask walls)
        {
            return Physics.CheckBox(
                target + Vector3.up * verticalOffset,
                halfExtents,
                Quaternion.identity,
                walls,
                QueryTriggerInteraction.Ignore);
        }

        /// <summary>Tells every mechanic about an accepted step.</summary>
        public static void Notify(Object actor, Vector3 from, Vector3 to)
        {
            CollapsingTile.NotifyActorStep(actor, from, to);
            TimedSwitch.NotifyActorStep(actor, from, to);
            LaserGate.NotifyActorStep(actor, from, to);
            TeleporterPad.NotifyActorStep(actor, from, to);
        }

        /// <summary>Returns the assigned mask, or the mask of the named layer when none is assigned.</summary>
        public static LayerMask MaskOrLayer(LayerMask assigned, string layerName)
        {
            return assigned.value != 0 ? assigned : (LayerMask)LayerMask.GetMask(layerName);
        }

        private static T FindOnCell<T>(
            Vector3 position,
            float centreY,
            Vector3 halfExtents,
            QueryTriggerInteraction triggers) where T : Component
        {
            Vector3 centre = new Vector3(Mathf.Round(position.x), centreY, Mathf.Round(position.z));
            int count = Physics.OverlapBoxNonAlloc(centre, halfExtents, Hits, Quaternion.identity, ~0, triggers);
            for (int i = 0; i < count; i++)
            {
                T found = Hits[i].GetComponentInParent<T>();
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
