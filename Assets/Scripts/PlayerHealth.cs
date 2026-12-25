using UnityEngine;

/// <summary>
/// 主角生命值（Undertale 风格：上限 20）。
/// 规则：
///   - 只有敌人"正在攻击"时才会结算伤害（参考绝区零：常态碰撞不掉血）
///   - 从上方踩到敌人不受伤
///   - 格挡状态下完全挡下伤害，并让敌人晕眩
///   - 掉出地图直接摔死
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    public int maxHp = 20;
    public int damagePerHit = 5;
    public float invincibleTime = 1f;
    public float killY = -8f;
    public float blockCooldown = 0.35f;
    public float blockStunTime = 0.8f;

    public int Hp { get; private set; }
    public bool IsDead { get; private set; }
    public int TotalDamageTaken { get; private set; }

    private float timer;
    private float blockTimer;
    private PlayerController controller;

    void Start()
    {
        Hp = maxHp;
        controller = GetComponent<PlayerController>();
        Debug.Log("[生命] 开局 HP = " + Hp + " / " + maxHp);
    }

    void Update()
    {
        if (timer > 0f) timer -= Time.deltaTime;
        if (blockTimer > 0f) blockTimer -= Time.deltaTime;

        if (!IsDead && transform.position.y < killY)
        {
            Debug.Log("[生命] 掉出地图，直接死亡");
            Hp = 0;
            Die();
        }
    }

    void OnCollisionEnter2D(Collision2D c) { HandleContact(c.gameObject, c); }
    void OnCollisionStay2D(Collision2D c)  { HandleContact(c.gameObject, c); }
    void OnTriggerEnter2D(Collider2D c)    { HandleContact(c.gameObject, null); }
    void OnTriggerStay2D(Collider2D c)     { HandleContact(c.gameObject, null); }

    void HandleContact(GameObject other, Collision2D c)
    {
        if (!other.CompareTag("Enemy")) return;

        EnemyHealth enemy = other.GetComponent<EnemyHealth>();
        if (enemy == null || enemy.IsDead) return;

        // ★ 关键：敌人没在攻击 = 常态碰撞，不掉血
        if (!enemy.IsAttacking) return;

        // 从上方踩到敌人：不受伤
        if (c != null && IsStomp(c)) return;

        int dmg = enemy.contactDamage;

        // 格挡：完全挡下，并让敌人晕眩
        if (controller != null && controller.IsBlocking && !IsDead)
        {
            if (blockTimer > 0f) return;
            blockTimer = blockCooldown;

            float bdx = transform.position.x - other.transform.position.x;
            controller.OnBlocked(bdx >= 0f ? 1f : -1f);

            enemy.Stun(blockStunTime);

            Debug.Log("[格挡] 挡下 " + dmg + " 点伤害，敌人晕眩 " + blockStunTime + " 秒");
            return;
        }

        TakeDamage(other, dmg);
    }

    bool IsStomp(Collision2D c)
    {
        for (int i = 0; i < c.contactCount; i++)
        {
            if (c.GetContact(i).normal.y > 0.5f) return true;
        }
        return false;
    }

    public void TakeDamage(GameObject from = null, int dmg = -1)
    {
        if (IsDead || timer > 0f) return;
        if (dmg < 0) dmg = damagePerHit;

        timer = invincibleTime;
        Hp -= dmg;
        TotalDamageTaken += dmg;
        if (Hp < 0) Hp = 0;

        Debug.Log("[生命] 受伤 " + dmg + " 点，剩余 HP = " + Hp + " / " + maxHp);

        if (controller != null)
        {
            float dir = 1f;
            if (from != null)
            {
                float dx = transform.position.x - from.transform.position.x;
                dir = dx >= 0f ? 1f : -1f;
            }
            controller.OnHit(dir);
        }

        if (Hp <= 0) Die();
    }

    void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (controller != null) controller.isDead = true;
        Debug.Log("[生命] HP 归零 —— GAME OVER");
    }
}