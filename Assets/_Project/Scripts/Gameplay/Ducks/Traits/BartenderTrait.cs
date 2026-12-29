using System.Collections;
using UnityEngine;

namespace Rubber.Gameplay.Ducks.Traits
{
    internal sealed class BartenderTrait : DuckTrait
    {
        private Transform shaker;
        private bool busy;

        protected override RubberDuckTraitExecution Setup()
        {
            shaker = context.Transform.Find("Visual/Shaker");
            return new(shaker != null, -1f);
        }

        public override TraitInteractionResult OnInteract(GameObject player)
        {
            if (!context.Duck.IsHeld) return TraitInteractionResult.Continue;
            if (!busy) context.Duck.StartCoroutine(Shake());
            return TraitInteractionResult.Consumed;
        }

        private IEnumerator Shake()
        {
            busy = true;
            Vector3 rest = shaker.localPosition;
            Quaternion pose = shaker.localRotation;
            Vector3 cuff = new(-.094f, .088f, .049f);
            Sfx.Play("shaker", gain: .57f, owner: shaker);
            const float duration = 1.985f;
            for (float t = 0; t < duration && context.Duck.IsHeld; t += Time.deltaTime)
            {
                float lift = Mathf.SmoothStep(0, 1, t / .2f) *
                             Mathf.SmoothStep(0, 1, (duration - t) / .32f);
                // Pivot at the cuff so the glove stays attached throughout each stroke.
                float phase = Mathf.Max(0, t - .08f) * Mathf.PI * 7f;
                float beat = Mathf.Sin(phase);
                Quaternion swing = Quaternion.Euler(lift * (-22f - 39f * beat), 0f, lift * (8f + 6f * beat));
                shaker.localPosition = cuff + swing * (rest - cuff);
                shaker.localRotation = swing * pose * Quaternion.Euler(14f * lift * Mathf.Cos(phase), 0, 0);
                yield return null;
            }
            Sfx.Stop("shaker", shaker);
            shaker.SetLocalPositionAndRotation(rest, pose);
            busy = false;
        }
    }
}
