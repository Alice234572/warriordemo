using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 关卡出口：敌人清完后开启，玩家走进去加载下一个场景。
/// </summary>
public class LevelGate : MonoBehaviour
{
    public string nextScene;
    public bool requiresClear = true;
    public SpriteRenderer visual;
    public Color lockedColor = new Color(0.45f, 0.15f, 0.15f, 0.45f);
    public Color openColor = new Color(0.45f, 0.95f, 1f, 0.9f);
    public float bobSpeed = 2f;

    private bool open;
    private EnemyHealth[] enemies;

    void Start()
    {
        enemies = FindObjectsOfType<EnemyHealth>();
        open = !requiresClear || AllDead();
        Apply();
    }

    void Update()
    {
        if (open)
        {
            // 开启后做一点呼吸浮动
            if (visual != null)
            {
                float s = 1f + Mathf.Sin(Time.time * bobSpeed) * 0.04f;
                visual.transform.localScale = new Vector3(s, s, 1f);
            }
            return;
        }

        if (AllDead())
        {
            open = true;
            Apply();
        }
    }

    bool AllDead()
    {
        if (enemies == null) return true;
        for (int i = 0; i < enemies.Length; i++)
            if (enemies[i] != null && !enemies[i].IsDead) return false;
        return true;
    }

    void Apply()
    {
        if (visual != null) visual.color = open ? openColor : lockedColor;
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = open;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!open) return;
        if (!other.CompareTag("Player")) return;
        Debug.Log("[关卡] 进入下一个场景: " + nextScene);
        if (!string.IsNullOrEmpty(nextScene)) SceneManager.LoadScene(nextScene);
    }
}