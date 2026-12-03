using UnityEngine;

namespace Rivals.Characters
{
    public enum PiratePose
    {
        Idle,
        Move,
        Attack,
        Hurt,
        Death
    }

    [RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public sealed class PirateUnitAnimator : MonoBehaviour
    {
        private static readonly int[] StateIds =
        {
            Animator.StringToHash("Base Layer.Idle"),
            Animator.StringToHash("Base Layer.Move"),
            Animator.StringToHash("Base Layer.Attack"),
            Animator.StringToHash("Base Layer.Hurt"),
            Animator.StringToHash("Base Layer.Death")
        };

        private Animator animator;
        private SpriteRenderer art;
        private float attackLength = .5f;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            art = GetComponent<SpriteRenderer>();
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                if (clip.name == "Attack") attackLength = clip.length;
        }

        public void Play(PiratePose pose)
        {
            animator.speed = 1;
            animator.Play(StateIds[(int)pose], 0, 0);
        }

        internal void Windup(float seconds)
        {
            Play(PiratePose.Attack);
            animator.speed = attackLength * .40f / Mathf.Max(.05f, seconds);
        }

        internal void FollowThrough(float seconds)
        {
            animator.Play(StateIds[(int)PiratePose.Attack], 0, .40f);
            animator.speed = attackLength * .60f / seconds;
        }

        internal void SetHighlighted(bool highlighted)
        {
            art.color = highlighted ? Color.white : new Color(0.86f, 0.86f, 0.90f);
        }
    }
}
