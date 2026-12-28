using Rubber.Gameplay.Ducks;
using Rubber.Gameplay.Interaction;
using UnityEngine;

namespace Rubber.Gameplay.Player
{
    // Keep the capsule on its original foothold. Only the first-person viewpoint
    // settles onto the furniture, so standing never needs a teleport or unstick.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInputReader))]
    public sealed class PlayerRest : MonoBehaviour
    {
        public enum Pose { Standing, Seat, Reclined }
        public Pose RestPose { get; private set; }
        public bool IsResting => RestPose != Pose.Standing;

        private PlayerInputReader input;
        private PlayerCamera view;
        private PlayerMovement movement;
        private PlayerDuckCarrier hands;
        private PlayerInteractionDetector detector;
        private Vector3 foot, standingEye, startEye, endEye;
        private Vector2 startAngles, endAngles;
        private float progress, duration, nextCheck;
        private bool rising, autoLook;
        private string contactSound;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            input.Rest = this;
            view = GetComponent<PlayerCamera>();
            movement = GetComponent<PlayerMovement>();
            hands = GetComponent<PlayerDuckCarrier>();
            detector = GetComponent<PlayerInteractionDetector>();
        }

        public Pose AvailablePose => FindSeat(out _, out _, out _);
        public bool IsStandingUp => rising && IsResting;

        private Pose FindSeat(out Vector3 eye, out Vector3 facing, out string surface)
        {
            eye = facing = default;
            surface = null;
            if (!isActiveAndEnabled || !input.isActiveAndEnabled || IsResting || !movement.IsGrounded ||
                (hands && hands.HandsFull) || (TryGetComponent(out PlayerAudio audio) && audio.IsWet))
                return Pose.Standing;

            var pivot = view.Pivot;
            var ray = new Ray(pivot.position, pivot.forward);
            if (!Physics.Raycast(ray, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || !TrySeat(hit, out eye, out facing, out bool recline, out surface))
                return Pose.Standing;

            if ((eye - pivot.position).sqrMagnitude > 9f || Blocked(pivot.position, eye))
                return Pose.Standing;
            return recline ? Pose.Reclined : Pose.Seat;
        }

        public bool TryRest()
        {
            var pose = FindSeat(out var eye, out var facing, out var surface);
            if (pose == Pose.Standing) return false;

            bool bench = surface.Contains("Bench") || surface == "Seat base";
            contactSound = bench || surface.Contains("Chair")
                ? "seat_wood" : "seat_soft";
            Sfx.Play("clothes", gain: .105f, gap: .45f);
            foot = transform.position;
            var pivot = view.Pivot;
            movement.ClearInput();
            if (detector) detector.Suspended = true;
            view.ResetStepSmoothing();
            RestPose = pose;
            standingEye = startEye = pivot.localPosition;
            endEye = pivot.parent.InverseTransformPoint(eye);
            startAngles = view.Angles;
            var local = pivot.parent.InverseTransformDirection(facing);
            var turn = Mathf.DeltaAngle(startAngles.x, Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg);
            endAngles = new Vector2(startAngles.x + turn, pose == Pose.Reclined ? -27 : 3);
            duration = Mathf.Max(.79f, Vector3.Distance(startEye, endEye) * .5f, Mathf.Abs(turn) / 122f);
            if (bench) duration *= .75f;
            progress = 0;
            autoLook = true;
            rising = false;
            nextCheck = Time.time + .15f;
            return true;
        }

        internal void Look(Vector2 delta)
        {
            if (delta.sqrMagnitude <= 0) return;
            autoLook = false;
            view.Look(delta);
        }

        public void StandUp()
        {
            if (!IsResting || rising) return;
            if (progress >= .3f) Sfx.Play("seat_rise", gain: .15f);
            rising = true;
            autoLook = false;
            startEye = view.Pivot.localPosition;
            endEye = standingEye;
            duration = Mathf.Clamp(Vector3.Distance(startEye, endEye) * .35f, .22f, .8f);
            progress = 0;
        }

        private void LateUpdate()
        {
            if (!IsResting || !input.isActiveAndEnabled || Time.deltaTime == 0) return;
            var pivot = view.Pivot;
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + .15f;
                // A door may have moved into the path or the footing may have disappeared.
                if ((foot - transform.position).sqrMagnitude > .04f ||
                    Blocked(pivot.parent.TransformPoint(standingEye), pivot.parent.TransformPoint(rising ? startEye : endEye)))
                {
                    Finish();
                    return;
                }
            }
            if (progress >= 1) return;
            // Trigger on contact, so cancelling halfway never leaves a delayed impact.
            float previous = progress;
            progress = Mathf.MoveTowards(progress, 1f, Time.deltaTime / duration);
            if (!rising && previous < .64f && progress >= .64f)
                Sfx.Play(contactSound, gain: .19f);
            float t = Mathf.SmoothStep(0, 1, progress);
            pivot.localPosition = Vector3.Lerp(startEye, endEye, t);
            if (autoLook) view.SetAngles(Vector2.Lerp(startAngles, endAngles, t));
            if (rising && progress >= 1) Finish();
        }

        private static bool Blocked(Vector3 from, Vector3 to) =>
            Physics.CheckCapsule(from, to, .12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        private void Finish()
        {
            if (view && view.Pivot) view.Pivot.localPosition = standingEye;
            if (detector) detector.Suspended = false;
            RestPose = Pose.Standing;
        }

        private void OnDisable()
        {
            if (IsResting) Finish();
        }

        // Seats use the local axes of the existing villa furniture. Hit position
        // selects a place on long sofas and benches instead of snapping to center.
        private static bool TrySeat(RaycastHit hit, out Vector3 eye, out Vector3 forward, out bool recline, out string surface)
        {
            recline = false;
            surface = null;
            for (var t = hit.collider.transform; t; t = t.parent)
            {
                var name = t.name;
                if (name.Contains("_LOD")) continue;
                float x = t.InverseTransformPoint(hit.point).x;
                var seat = new Vector3(0, .4f, .04f);
                forward = t.forward;
                if (name.StartsWith("Lounger"))
                {
                    bool wide = name.StartsWith("LoungerC");
                    recline = true;
                    seat = wide ? new Vector3(Mathf.Clamp(x, -.73f, .73f), .79f, -.55f)
                                : new Vector3(0, .61f, -.62f);
                }
                else if (name.StartsWith("CouchD"))
                    seat.x = Mathf.Clamp(x, -.65f, .65f);
                else if (name.StartsWith("Promenade Bench"))
                    seat = new Vector3(Mathf.Clamp(x, -.65f, .65f), .46f, 0);
                else if (name.StartsWith("BenchStraight"))
                    seat.x = Mathf.Clamp(x, -.27f, .27f);
                else if (name.StartsWith("leather couch corner") || name.StartsWith("BenchCorner"))
                {
                    seat.x = seat.z = .14f;
                    forward += t.right;
                }
                else if (name == "CouchPoolStraight")
                {
                    seat.z = -.08f;
                    forward = -t.forward;
                }
                else if (name == "Seat base" && t.parent && t.parent.name == "Teak garden seat")
                    seat = new Vector3(Mathf.Clamp(x, -.43f, .43f), .52f, 0);
                else if (name != "CouchC" && name != "LeatherSeat" && name != "LoungeChair" &&
                         !name.StartsWith("GardenChair") && !name.StartsWith("DiningChair") &&
                         !name.StartsWith("leather couch straight"))
                    continue;

                surface = name;
                eye = t.TransformPoint(seat) + Vector3.up * (recline ? .29f : .81f);
                return true;
            }
            eye = forward = default;
            return false;
        }
    }
}
