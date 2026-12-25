using UnityEngine;

/// <summary>
/// 精英怪：巨蜂（飞行，无视地形）。
/// 行为：悬停跟随 → 靠近后【蓄力(停住/变红/头顶感叹号)】→【冲刺攻击(只有这段有伤害)】→ 恢复。
/// 血量低时会"狂暴"（冲刺更频繁、移动更快）。
/// </summary>
public class EliteBee : MonoBehaviour
{
    public float moveSpeed = 3.2f;
    public float attackRange = 2.8f;
    public float attackCooldown = 1.15f;
    public float windupTime = 0.42f;
    public float attackDuration = 0.4f;
    public float recoverTime = 0.3f;
    public float lungeSpeed = 11f;
    public float hoverHeight = 1.0f;
    public float detectRange = 12f;

    [Header("狂暴")]
    public float enrageCooldownScale = 0.65f;   // 血量过半后冷却缩短
    public float enrageSpeedScale = 1.15f;

    public Animator animator;
    public SpriteRenderer warning;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private EnemyHealth health;
    private Transform player;

    private enum State { Approach, Windup, Attack, Recover }
    private State state = State.Approach;

    private float cooldown;
    private float stateTimer;
    private Vector2 attackDir;
    private float stunTimer;
    private int baseContactDamage;
    private Color baseColor = Color.white;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        health = GetComponent<EnemyHealth>();
        if (animator == null) animator = GetComponent<Animator>();
        if (health != null) baseContactDamage = health.contactDamage;
        if (sr != null) baseColor = sr.color;
        if (warning != null) warning.enabled = false;

        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) player = p.transform;
    }

    bool Enraged()
    {
        return health != null && health.maxHp > 0 && health.Hp * 2 <= health.maxHp;
    }

    public void Stun(float seconds)
    {
        if (health != null && health.IsDead) return;

        stunTimer = seconds;
        state = State.Recover;
        stateTimer = 0.2f;

        if (health != null) health.IsAttacking = false;
        if (animator != null) { animator.ResetTrigger("Attack"); animator.SetFloat("Speed", 0f); }
        if (sr != null) sr.color = new Color(0.78f, 0.86f, 1f, 1f);
        if (warning != null) warning.enabled = false;
    }

    void Update()
    {
        if (health != null && health.IsDead)
        {
            if (rb != null) rb.velocity = Vector2.zero;
            if (warning != null) warning.enabled = false;
            return;
        }

        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
            if (stunTimer <= 0f)
            {
                if (sr != null) sr.color = baseColor;
                cooldown = 0.6f;
            }
            if (rb != null) rb.velocity = Vector2.zero;
            return;
        }

        if (cooldown > 0f) cooldown -= Time.deltaTime;

        Vector2 toTarget = Vector2.zero;
        float dist = 999f;
        if (player != null)
        {
            Vector2 target = (Vector2)player.position + new Vector2(0f, hoverHeight);
            toTarget = target - (Vector2)transform.position;
            dist = toTarget.magnitude;
        }

        switch (state)
        {
            case State.Approach:
                if (player != null && dist < attackRange && cooldown <= 0f)
                {
                    state = State.Windup;
                    stateTimer = windupTime;

                    if (animator != null) animator.SetFloat("Speed", 0f);
                    if (sr != null) sr.color = new Color(1f, 0.55f, 0.55f, 1f);
                    if (warning != null) warning.enabled = true;
                }
                break;

            case State.Windup:
                stateTimer -= Time.deltaTime;

                if (warning != null)
                    warning.color = new Color(1f, 1f, 1f, 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 14f)));

                if (stateTimer <= 0f)
                {
                    state = State.Attack;
                    stateTimer = attackDuration;

                    attackDir = (player != null)
                        ? ((Vector2)player.position - (Vector2)transform.position).normalized
                        : Vector2.right;

                    if (animator != null) animator.SetTrigger("Attack");
                    if (warning != null) warning.enabled = false;
                    if (sr != null) sr.color = Color.white;
                    if (health != null) health.IsAttacking = true;
                }
                break;

            case State.Attack:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    state = State.Recover;
                    stateTimer = recoverTime;

                    if (health != null) health.IsAttacking = false;
                    cooldown = Enraged() ? attackCooldown * enrageCooldownScale : attackCooldown;
                }
                break;

            case State.Recover:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f) state = State.Approach;
                break;
        }

        if (animator != null)
            animator.SetFloat("Speed", dist < detectRange ? 1f : 0f);
    }

    void FixedUpdate()
    {
        if (rb == null) return;
        if (health != null && health.IsDead) { rb.velocity = Vector2.zero; return; }
        if (stunTimer > 0f) { rb.velocity = Vector2.zero; return; }

        float speedNow = Enraged() ? moveSpeed * enrageSpeedScale : moveSpeed;

        switch (state)
        {
            case State.Approach:
                if (player != null)
                {
                    Vector2 target = (Vector2)player.position + new Vector2(0f, hoverHeight);
                    Vector2 dir = target - (Vector2)transform.position;
                    float dist = dir.magnitude;

                    // 飞行无视地形（不检测墙）
                    rb.velocity = dist > 0.4f
                        ? dir.normalized * Mathf.Min(speedNow, dist * 4f)
                        : Vector2.zero;
                }
                break;

            case State.Windup:
            case State.Recover:
                rb.velocity = Vector2.zero;
                break;

            case State.Attack:
                rb.velocity = attackDir * lungeSpeed;
                break;
        }

        if (sr != null && Mathf.Abs(rb.velocity.x) > 0.1f)
            sr.flipX = rb.velocity.x > 0f;
    }
}