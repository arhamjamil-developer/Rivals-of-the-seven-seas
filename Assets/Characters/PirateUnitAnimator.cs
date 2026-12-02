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

        private void Awake()
        {
            animator = GetComponent<Animator>();
            art = GetComponent<SpriteRenderer>();
        }

        public void Play(PiratePose pose)
        {
            animator.Play(StateIds[(int)pose], 0, 0);
        }

        internal void SetHighlighted(bool highlighted)
        {
            art.color = highlighted ? Color.white : new Color(0.86f, 0.86f, 0.90f);
        }
    }
}
