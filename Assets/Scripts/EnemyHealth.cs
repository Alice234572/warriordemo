using UnityEngine;

/// <summary>
/// 敌人生命值：被打就消散。
/// 动画交给 Animator：受击播 Hit，死亡播 Dead（消散）。
/// </summary>
public class EnemyHealth : MonoBehaviour
{
    public int maxHp = 30;
    public int contactDamage = 5;
    public float vanishTime = 0.30f;

    public int Hp { get; private set; }
    public bool IsDead { get; private set; }
    public Animator animator;

    /// <summary>这个敌人此刻是否在"攻击动作"中（只有攻击中才结算伤害）。</summary>
    [HideInInspector] public bool IsAttacking = false;

    private EnemyPatrol patrol;
    private EliteBee bee;
    private float dieTimer;

    void Start()
    {
        Hp = maxHp;
        patrol = GetComponent<EnemyPatrol>();
        bee = GetComponent<EliteBee>();
        if (animator == null) animator = GetComponent<Animator>();
    }

    void Update()
    {
        if (!IsDead) return;
        dieTimer += Time.deltaTime;
        if (dieTimer >= vanishTime) Destroy(gameObject);
    }

    public void TakeDamage(int dmg)
    {
        if (IsDead) return;

        Hp -= dmg;
        Debug.Log("[敌人] 受击，剩余 HP = " + Hp + " / " + maxHp);

        if (Hp <= 0)
        {
            Hp = 0;
            Die();
        }
        else if (animator != null)
        {
            animator.SetTrigger("Hit");
        }
    }

    /// <summary>让这个敌人晕眩一段时间（被格挡时触发）。</summary>
    public void Stun(float seconds)
    {
        if (IsDead) return;
        if (patrol != null) patrol.Stun(seconds);
        if (bee != null) bee.Stun(seconds);
    }

    void Die()
    {
        IsDead = true;
        dieTimer = 0f;

        IsAttacking = false;
        if (animator != null) animator.SetBool("Dead", true);
        if (patrol != null) patrol.enabled = false;
        if (bee != null) bee.enabled = false;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.velocity = Vector2.zero;

        Debug.Log("[敌人] 被击败");
    }
}