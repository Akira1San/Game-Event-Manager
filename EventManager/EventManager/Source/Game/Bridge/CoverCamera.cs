using System;
using FlaxEngine;

namespace Game
{
    /// <summary>
    /// A camera-only peek (Task_FPS Phase 3 Part D). Put this on the first-person player, beside
    /// its EventSheet; it finds the camera child and slides it along the view's right axis from the
    /// sheet's <c>my Peek</c> value (-1 left, 0 centre, 1 right), eased. With <c>my InCover</c> at
    /// 0 the camera returns to its authored centre.
    ///
    /// Why a component and not a word: the language can move an actor, but a peek must move the
    /// eyes and leave the body — and the shot — where they are. An "aim offset" and a blind-fire
    /// accuracy penalty are deliberately parked in DESIGN.md §9: a bullet leaves the body
    /// (<c>spawn Bullet at me offset 30</c>) and there is no spread term to penalise.
    ///
    /// The camera's authored local position is captured once, so the slide is relative to whatever
    /// eye height the scene uses. Nothing is written back to the sheet: the sheet owns
    /// <c>my Peek</c> / <c>my InCover</c>, this class only reads them.
    ///
    /// The camera is cached after the first lookup and only looked up again when it is missing or
    /// destroyed. Re-finding it every frame would re-capture its centre from wherever the previous
    /// frame left it, so a camera that is not a direct child of the player (under a pivot, say)
    /// would creep away from its rest spot instead of easing around it.
    /// </summary>
    public class CoverCamera : Script
    {
        [Tooltip("How far the camera slides at full peek, in world units (the project authors scenes in centimetres).")]
        public float PeekDistance = 40f;

        [Tooltip("How fast the camera eases to the peeked spot, in units per second.")]
        public float EaseSpeed = 120f;

        private const string PeekVariable = "Peek";
        private const string CoverVariable = "InCover";

        private FlaxEngine.Camera _camera;
        private Vector3 _centre;
        private bool _centred;
        private float _offset;

        public override void OnUpdate()
        {
            EventRuntime runtime = EventsManager.Instance?.Runtime;
            if (runtime == null || Actor == null || Actor.Scene == null)
                return;
            if (_camera == null || _camera.Scene == null)
            {
                if (!FlaxWorld.TryFindCameraUnder(Actor, out _camera))
                {
                    _camera = null;
                    // A camera that comes back later must not inherit the destroyed one's centre.
                    _centred = false;
                    return;
                }
                _centred = false;
            }
            if (!_centred)
            {
                _centre = _camera.LocalPosition;
                _centred = true;
            }

            double peek = NumberOf(runtime.Variables, Actor, PeekVariable);
            double cover = NumberOf(runtime.Variables, Actor, CoverVariable);
            float target = cover > 0 ? (float)Math.Max(-1.0, Math.Min(1.0, peek)) * PeekDistance : 0f;

            float step = Math.Max(0f, EaseSpeed) * Time.DeltaTime;
            if (Math.Abs(target - _offset) <= step)
                _offset = target;
            else
                _offset += Math.Sign(target - _offset) * step;

            // `LocalPosition` is in the parent's space, so the slide has to be expressed there too.
            // A world `Vector3.Right` only matches the view's right when the parent is unrotated —
            // under a rotated pivot it would peek forward or toward the pivot's side. The camera's
            // own local rotation carries the view's right into that space, whichever actor holds
            // the yaw, so turning the player keeps the slide lateral.
            Vector3 right = Vector3.Transform(Vector3.Right, _camera.LocalOrientation);
            _camera.LocalPosition = _centre + right * _offset;
        }

        private static double NumberOf(EventVariables variables, object actor, string name)
        {
            if (variables == null || actor == null || !variables.HasLocal(actor, name))
                return 0;
            return variables.GetLocal(actor, name).AsNumber();
        }
    }
}
