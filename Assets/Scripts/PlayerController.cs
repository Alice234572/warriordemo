using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 主角控制：移动、跳跃、攻击、格挡（有耐力限制）、受击击退。
/// 输入走 PlayerInput 组件 + PlayerControls.inputactions 资源，每帧直接读取动作值。
/// </summary>
public class PlayerController : MonoBehaviour
{
    public float moveSpeed = 5f;
    public float blockMoveSpeed = 1.6f;     // 格挡时移动速度
    public float jumpForce = 10f;
    public float attackDuration = 0.45f;
    public float knockbackForce = 6f;

    [Header("攻击判定")]
    public int attackDamage = 10;
    public float attackBoxWidth = 1.4f;
    public float attackBoxHeight = 1.3f;
    public float attackBoxOffsetX = 0.9f;
    public float attackBoxOffsetY = 0.7f;

    [Header("格挡耐力")]
    public float maxGuard = 100f;           // 盾牌耐力上限
    public float guardRegen = 14f;          // 不举盾时每秒恢复
    public float guardRegenDelay = 1.2f;    // 停止举盾后多久开始恢复
    public float guardHoldDrain = 26f;      // 举盾时每秒消耗
    public float guardHitCost = 45f;        // 挡下一次攻击额外消耗
    public float guardBreakTime = 2f;     // 破防后多久不能格挡

    [HideInInspector] public bool isDead = false;

    // ---- 给 PlayerAnimator / HUD 读的状态 ----
    public float MoveInput { get; private set; }
    public bool IsGrounded { get; private set; }
    public bool IsAttacking { get; private set; }
    public bool IsBlocking { get; private set; }
    public bool GuardBroken { get; private set; }
    public float Guard { get; private set; }
    public float GuardRatio { get { return maxGuard <= 0f ? 0f : Mathf.Clamp01(Guard / maxGuard); } }
    public float HitTimer { get; private set; }
    public int Facing { get; private set; } = 1;

    public PlayerInput playerInput;        // 在 Inspector 里挂
    public InputActionAsset actions;       // 兜底：也可直接拖 .inputactions

    private InputAction moveAction, jumpAction, attackAction, blockAction;
    private Rigidbody2D rb;
    private bool jumpRequested;
    private bool attackRequested;
    private bool blockHeld;
    private float attackTimer;
    private bool attackHitDone;
    private float regenTimer;
    private float breakTimer;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        Guard = maxGuard;
    }

    void Start()
    {
        if (playerInput == null) playerInput = GetComponent<PlayerInput>();

        InputActionAsset asset = (playerInput != null) ? playerInput.actions : null;
        if (asset == null) asset = actions;

        if (asset != null)
        {
            moveAction   = asset.FindAction("Move",   false);
            jumpAction   = asset.FindAction("Jump",   false);
            attackAction = asset.FindAction("Attack", false);
            blockAction  = asset.FindAction("Block",  false);

            InputActionMap map = asset.FindActionMap("Player", false);
            if (map != null) map.Enable();

            Debug.Log("[输入] Move=" + (moveAction != null) + " Jump=" + (jumpAction != null)
                    + " Attack=" + (attackAction != null) + " Block=" + (blockAction != null));
        }
        else
        {
            Debug.LogError("[输入] 没找到 InputActionAsset！PlayerInput 的 Actions 为空");
        }
    }

    void Update()
    {
        if (isDead)
        {
            MoveInput = 0f;
            attackRequested = false;
            IsBlocking = false;
            return;
        }

        if (HitTimer > 0f) HitTimer -= Time.deltaTime;

        // ---- 每帧直接读动作值 ----
        if (moveAction != null) MoveInput = moveAction.ReadValue<float>();
        if (jumpAction != null && jumpAction.WasPressedThisFrame()) jumpRequested = true;
        if (attackAction != null && attackAction.WasPressedThisFrame()) attackRequested = true;
        if (blockAction != null) blockHeld = blockAction.IsPressed();

        // ---- 破防计时 ----
        if (breakTimer > 0f)
        {
            breakTimer -= Time.deltaTime;
            if (breakTimer <= 0f) GuardBroken = false;
        }

        // ---- 格挡判定：站在地上、没攻击、没被击退、没破防、还有耐力 ----
        IsBlocking = blockHeld && IsGrounded && !IsAttacking && HitTimer <= 0f
                     && !GuardBroken && Guard > 0f;

        // ---- 耐力消耗 / 恢复 ----
        if (IsBlocking)
        {
            Guard -= guardHoldDrain * Time.deltaTime;
            regenTimer = guardRegenDelay;
            if (Guard <= 0f)
            {
                Guard = 0f;
                BreakGuard();
            }
        }
        else
        {
            if (regenTimer > 0f) regenTimer -= Time.deltaTime;
            else Guard = Mathf.Min(maxGuard, Guard + guardRegen * Time.deltaTime);
        }

        // 朝向锁定：攻击时不改朝向
        if (!IsAttacking && Mathf.Abs(MoveInput) > 0.01f)
            Facing = MoveInput > 0f ? 1 : -1;

        if (IsAttacking)
        {
            attackTimer -= Time.deltaTime;

            if (!attackHitDone && attackTimer < attackDuration - 0.18f)
            {
                attackHitDone = true;
                DoAttackHit();
            }

            if (attackTimer <= 0f) IsAttacking = false;
            MoveInput = 0f;
        }
        else if (attackRequested && HitTimer <= 0f && !IsBlocking)
        {
            IsAttacking = true;
            attackTimer = attackDuration;
            attackHitDone = false;
            MoveInput = 0f;
        }

        attackRequested = false;
        if (IsBlocking) jumpRequested = false;   // 举盾时不能跳
    }

    void FixedUpdate()
    {
        // 脚底向下打短射线，判断是否落地
        IsGrounded = false;
        RaycastHit2D[] hits = Physics2D.RaycastAll(
            transform.position + new Vector3(0f, 0.10f, 0f), Vector2.down, 0.25f);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider != null && !hits[i].collider.isTrigger && hits[i].collider.gameObject != gameObject)
            {
                IsGrounded = true;
                break;
            }
        }

        Vector2 v = rb.velocity;

        if (!isDead && HitTimer <= 0f)
        {
            float sp = IsBlocking ? blockMoveSpeed : moveSpeed;
            v.x = MoveInput * sp;
        }

        if (jumpRequested)
        {
            if (IsGrounded && !IsAttacking && HitTimer <= 0f && !IsBlocking)
                v.y = jumpForce;

            jumpRequested = false;
        }

        rb.velocity = v;
    }

    /// <summary>破防：盾牌被震开，一段时间内不能格挡，并小幅僵直。</summary>
    void BreakGuard()
    {
        if (GuardBroken) return;

        GuardBroken = true;
        breakTimer = guardBreakTime;
        IsBlocking = false;
        HitTimer = Mathf.Max(HitTimer, 0.35f);

        Debug.Log("[格挡] 盾牌被破防，接下来 " + guardBreakTime + " 秒不能格挡");
    }

    /// <summary>在身前生成判定框，命中范围内的敌人。</summary>
    void DoAttackHit()
    {
        Vector2 center = new Vector2(
            transform.position.x + Facing * attackBoxOffsetX,
            transform.position.y + attackBoxOffsetY);

        Collider2D[] found = Physics2D.OverlapBoxAll(center, new Vector2(attackBoxWidth, attackBoxHeight), 0f);

        int hitCount = 0;
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i].gameObject == gameObject) continue;

            EnemyHealth enemy = found[i].GetComponent<EnemyHealth>();
            if (enemy != null)
            {
                enemy.TakeDamage(attackDamage);
                hitCount++;
            }
        }

        if (hitCount > 0) Debug.Log("[攻击] 命中 " + hitCount + " 个敌人");
    }

    /// <summary>被敌人撞到：中断攻击、僵直、向后击退。</summary>
    public void OnHit(float knockDirX)
    {
        HitTimer = 0.35f;
        IsAttacking = false;
        if (rb != null)
            rb.velocity = new Vector2(knockDirX * knockbackForce, 4f);
    }

    /// <summary>格挡成功：轻微击退，并消耗一块耐力；耐力耗尽会破防。</summary>
    public void OnBlocked(float knockDirX)
    {
        if (rb != null)
            rb.velocity = new Vector2(knockDirX * knockbackForce * 0.35f, 1.5f);

        Guard -= guardHitCost;
        regenTimer = guardRegenDelay;

        if (Guard <= 0f)
        {
            Guard = 0f;
            BreakGuard();
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Vector3 center = new Vector3(
            transform.position.x + Facing * attackBoxOffsetX,
            transform.position.y + attackBoxOffsetY, 0f);
        Gizmos.DrawWireCube(center, new Vector3(attackBoxWidth, attackBoxHeight, 0.1f));
    }
}