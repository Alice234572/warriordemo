using UnityEngine;

/// <summary>
/// 野猪 AI：巡逻 → 发现玩家 → 蓄力(变红 + 头顶感叹号预警) → 冲撞(只有这段时间有伤害) → 恢复 → 巡逻。
/// 被格挡后会晕眩。
/// </summary>
public class EnemyPatrol : MonoBehaviour
{
    public float speed = 1.5f;
    public float leftX = -9f;
    public float rightX = -2f;

    [Header("冲撞")]
    public float detectRange = 5f;
    public float chargeSpeed = 8f;
    public float windupTime = 0.45f;
    public float chargeTime = 0.45f;
    public float recoverTime = 0.8f;
    public int damageNormal = 5;
    public int damageCharge = 10;

    [Header("预警")]
    public SpriteRenderer warning;       // 头顶的感叹号

    private int dir = 1;
    private SpriteRenderer sr;
    private Animator animator;
    private EnemyHealth health;
    private Transform player;

    private int state = 0;               // 0 巡逻 1 蓄力 2 冲撞 3 恢复 4 晕眩
    private float timer;
    private float chargeDir = 1f;
    private float cooldown;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        health = GetComponent<EnemyHealth>();
        if (warning != null) warning.enabled = false;

        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) player = p.transform;
    }

    void Update()
    {
        if (health != null && health.IsDead) { if (warning != null) warning.enabled = false; return; }

        if (cooldown > 0f) cooldown -= Time.deltaTime;

        switch (state)
        {
            case 0: Patrol(); break;
            case 1: Windup(); break;
            case 2: Charge(); break;
            case 3: Recover(); break;
            case 4: Stunned(); break;
        }
    }

    public void Stun(float seconds)
    {
        if (health != null && health.IsDead) return;

        state = 4;
        timer = seconds;

        if (health != null) { health.contactDamage = 0; health.IsAttacking = false; }
        if (sr != null) sr.color = new Color(0.78f, 0.86f, 1f, 1f);
        if (warning != null) warning.enabled = false;
        if (animator != null)
        {
            animator.SetBool("Charging", false);
            animator.SetFloat("Speed", 0f);
        }
    }

    void Stunned()
    {
        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            state = 0;
            cooldown = 1.2f;
            if (sr != null) sr.color = Color.white;
            if (health != null) health.contactDamage = damageNormal;
            if (animator != null) animator.SetFloat("Speed", 1f);
        }
    }

    /// <summary>前面（水平方向）是否有墙/平台。</summary>
    bool AheadBlocked(float dirSign, float dist)
    {
        Vector2 center = (Vector2)transform.position + new Vector2(dirSign * dist, 0.35f);
        Collider2D[] hits = Physics2D.OverlapBoxAll(center, new Vector2(0.3f, 0.5f), 0f);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D h = hits[i];
            if (h == null || h.isTrigger) continue;
            if (h.gameObject == gameObject) continue;
            if (h.gameObject.CompareTag("Player")) continue;
            if (h.gameObject.CompareTag("Enemy")) continue;
            return true;
        }
        return false;
    }

    void Patrol()
    {
        // 撞到墙就掉头
        if (AheadBlocked(dir, 0.7f)) dir = -dir;

        Vector3 p = transform.position;
        p.x += dir * speed * Time.deltaTime;

        if (p.x > rightX) { p.x = rightX; dir = -1; }
        if (p.x < leftX)  { p.x = leftX;  dir = 1;  }
        transform.position = p;

        if (sr != null) sr.flipX = dir > 0;

        if (player != null && cooldown <= 0f)
        {
            float dx = player.position.x - transform.position.x;
            float dy = Mathf.Abs(player.position.y - transform.position.y);

            if (Mathf.Abs(dx) < detectRange && dy < 2f)
            {
                chargeDir = dx >= 0f ? 1f : -1f;
                state = 1;
                timer = windupTime;

                if (sr != null)
                {
                    sr.flipX = chargeDir > 0f;
                    sr.color = new Color(1f, 0.55f, 0.55f, 1f);
                }
                if (warning != null) warning.enabled = true;
                if (animator != null)
                {
                    animator.SetFloat("Speed", 0f);
                    animator.SetBool("Charging", false);
                }
            }
        }
    }

    void Windup()
    {
        timer -= Time.deltaTime;

        // 感叹号闪烁
        if (warning != null)
            warning.color = new Color(1f, 1f, 1f, 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 14f)));

        if (timer <= 0f)
        {
            state = 2;
            timer = chargeTime;

            if (sr != null) sr.color = Color.white;
            if (warning != null) warning.enabled = false;
            if (animator != null) { animator.SetBool("Charging", true); animator.SetFloat("Speed", 1f); }

            if (health != null)
            {
                health.contactDamage = damageCharge;
                health.IsAttacking = true;      // ★ 只有冲撞期间才算攻击
            }
        }
    }

    void Charge()
    {
        timer -= Time.deltaTime;

        // 冲撞撞到墙提前结束
        if (AheadBlocked(chargeDir, 0.75f))
        {
            timer = 0f;
        }
        else
        {
            Vector3 p = transform.position;
            p.x += chargeDir * chargeSpeed * Time.deltaTime;
            transform.position = p;
        }

        if (timer <= 0f || transform.position.x < leftX - 2f || transform.position.x > rightX + 2f)
        {
            state = 3;
            timer = recoverTime;

            if (animator != null) { animator.SetBool("Charging", false); animator.SetFloat("Speed", 0f); }
            if (health != null) { health.contactDamage = damageNormal; health.IsAttacking = false; }
        }
    }

    void Recover()
    {
        timer -= Time.deltaTime;

        if (timer <= 0f)
        {
            state = 0;
            cooldown = 1.2f;
            if (animator != null) animator.SetFloat("Speed", 1f);
        }
    }
}