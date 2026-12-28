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

        // Only the collider under the reticle can grant a seat. In GameplayScene
        // BenchStraight and BenchCorner are serving counters, including the BBQ.
        // Child props (tablets, towels, etc.) must not inherit a lounger pose.
        private static bool TrySeat(RaycastHit hit, out Vector3 eye, out Vector3 forward, out bool recline, out string surface)
        {
            eye = forward = default;
            recline = false;
            surface = null;
            var collider = hit.collider;
            var t = collider.transform;
            var seat = new Vector3(0, .4f, .04f);
            forward = t.forward;

            if (collider is BoxCollider)
            {
                float x = t.InverseTransformPoint(hit.point).x;
                if (t.name.StartsWith("Promenade Bench ", System.StringComparison.Ordinal))
                    seat = new Vector3(Mathf.Clamp(x, -.65f, .65f), .46f, 0);
                else if (t.name == "Seat base" && t.parent && t.parent.name == "Teak garden seat")
                    seat = new Vector3(Mathf.Clamp(x, -.43f, .43f), .52f, 0);
                else
                    return false;
            }
            else if (collider is MeshCollider mesh && mesh.sharedMesh)
            {
                // The villa assets share collision meshes across numbered copies
                // and render LODs. Static batching only changes the render mesh.
                switch (mesh.sharedMesh.name)
                {
                    case "LoungeBedA":
                        recline = true;
                        seat = new Vector3(Mathf.Clamp(t.InverseTransformPoint(hit.point).x, -.73f, .73f), .79f, -.55f);
                        break;
                    case "lounger":
                    case "LoungerB_LOD1":
                        recline = true;
                        seat = new Vector3(0, .61f, -.62f);
                        break;
                    case "CouchD_LOD3":
                        // Only this sofa has its colliders on LOD children.
                        if (!t.parent || !t.parent.name.StartsWith("CouchD", System.StringComparison.Ordinal))
                            return false;
                        t = t.parent;
                        forward = t.forward;
                        seat.x = Mathf.Clamp(t.InverseTransformPoint(hit.point).x, -.65f, .65f);
                        break;
                    case "leather couch corner":
                        seat.x = seat.z = .14f;
                        forward += t.right;
                        break;
                    case "couch pool straight":
                        // The indoor modular set reuses this mesh with a different layout.
                        if (t.name != "CouchPoolStraight") return false;
                        seat.z = -.08f;
                        forward = -t.forward;
                        break;
                    case "Sofa_LOD2":
                    case "leather seat":
                    case "LoungeChair":
                    case "garden chair":
                    case "dining chair":
                    case "DiningChairB_LOD1":
                    case "leather couch straight":
                        break;
                    default:
                        return false;
                }
            }
            else return false;

            surface = t.name;
            eye = t.TransformPoint(seat) + Vector3.up * (recline ? .29f : .81f);
            return true;
        }
    }
}
