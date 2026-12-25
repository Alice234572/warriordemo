using UnityEngine;

/// <summary>
/// 把游戏状态写进 Animator 的参数，具体播哪段动画由 Animator Controller 决定。
/// 动画资源在 Assets/Animations/Player/ 下，可以双击在 Animation 窗口里编辑。
/// </summary>
public class PlayerAnimator : MonoBehaviour
{
    public Animator animator;

    private PlayerController pc;
    private PlayerHealth ph;
    private SpriteRenderer sr;

    private bool wasAttacking;
    private bool wasHurt;

    void Awake()
    {
        pc = GetComponent<PlayerController>();
        ph = GetComponent<PlayerHealth>();
        sr = GetComponent<SpriteRenderer>();

        if (animator == null) animator = GetComponent<Animator>();
    }

    void Update()
    {
        if (animator == null || pc == null) return;

        animator.SetFloat("Speed", Mathf.Abs(pc.MoveInput));
        animator.SetBool("IsGrounded", pc.IsGrounded);
        animator.SetBool("IsBlocking", pc.IsBlocking);
        animator.SetBool("Dead", ph != null && ph.IsDead);

        if (pc.IsAttacking && !wasAttacking) animator.SetTrigger("Attack");
        wasAttacking = pc.IsAttacking;

        bool hurt = pc.HitTimer > 0f;
        if (hurt && !wasHurt) animator.SetTrigger("Hit");
        wasHurt = hurt;

        if (sr != null)
        {
            sr.flipX = pc.Facing < 0;
            sr.color = Color.white;   // 格挡现在有盾牌素材了，不再用蓝色着色
        }
    }
}