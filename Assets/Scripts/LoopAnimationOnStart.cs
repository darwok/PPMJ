using UnityEngine;

public class LoopAnimationOnStart : MonoBehaviour
{
    [SerializeField] private Animator animator;

    void Start()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogError("Assign an Animator with a controller.", this);
            return;
        }

        animator.enabled = true;
        animator.speed = 1f;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Rebind();
        animator.Play(0, 0, 0f);
    }
}