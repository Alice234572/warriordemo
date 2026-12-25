using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using System.IO;
using UnityEngine.InputSystem;
using UnityEditor.Animations;

/// <summary>
/// 用代码自动搭建演示场景：背景 + 瓦片地面 + 主角 + 巡逻敌人 + HUD/GameOver。
/// 菜单 Demo/构建演示场景 可手动执行。
/// </summary>
public static class DemoBuilder
{
    const int TILE_PPU = 16;   // 瓦片：16 像素 = 1 单位
    const int CHAR_PPU = 32;   // 角色：32 像素 = 1 单位

    [MenuItem("Demo/构建演示场景")]
    public static void Build()
    {
        try
        {
            SetupTagsAndSortingLayers();
            ImportAllTextures();
            EnsureZeroFriction();
            InputActionAsset inputAsset = CreateInputAsset();
            BuildAnimations();

            for (int lv = 1; lv <= 3; lv++) BuildLevel(lv, inputAsset);

            EditorBuildSettings.scenes = new EditorBuildSettingsScene[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Level_1.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Level_2.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Level_3.unity", true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DemoBuilder] 构建成功（3 个关卡）");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[DemoBuilder] 构建失败: " + e.ToString());
            EditorApplication.Exit(1);
        }
    }
    // ================= 1. 标签与排序层 =================
    static void SetupTagsAndSortingLayers()
    {
        Object[] objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (objs == null || objs.Length == 0) { Debug.LogWarning("没找到 TagManager"); return; }

        SerializedObject so = new SerializedObject(objs[0]);

        SerializedProperty tags = so.FindProperty("tags");
        AddStringToList(tags, "Enemy");
        AddStringToList(tags, "Player");

        SerializedProperty layers = so.FindProperty("m_SortingLayers");
        AddSortingLayer(layers, "Background");
        AddSortingLayer(layers, "Ground");
        AddSortingLayer(layers, "Character");
        AddSortingLayer(layers, "Foreground");

        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

    static void AddStringToList(SerializedProperty list, string value)
    {
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).stringValue == value) return;
        list.InsertArrayElementAtIndex(list.arraySize);
        list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = value;
    }

    static void AddSortingLayer(SerializedProperty list, string name)
    {
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == name) return;

        list.InsertArrayElementAtIndex(list.arraySize);
        SerializedProperty item = list.GetArrayElementAtIndex(list.arraySize - 1);
        item.FindPropertyRelative("name").stringValue = name;
        item.FindPropertyRelative("uniqueID").intValue = name.GetHashCode();
        item.FindPropertyRelative("locked").boolValue = false;
    }

    // ================= 2. 贴图导入与切图 =================
    static void ImportAllTextures()
    {
        SetSingle("Assets/Art/Background/Background.png", TILE_PPU);

        SliceGrid("Assets/Art/Tiles/Tiles.png", 400, 400, 16, 16, TILE_PPU, "Tiles", 0.5f, 0.5f);

        // 玩家帧 64x80，底部有 16px 透明留白 -> 轴心抬到 16/80 = 0.2，站在地上才不会悬空
        // 轴心 X 固定 0.5（对称，flipX 翻转不会横移）；Y 按各自底部留白实测
        SliceGrid("Assets/Art/Character/Player-Idle-Sheet.png",   256, 80, 64, 80, CHAR_PPU, "PlayerIdle", 0.5f, 0.200f);
        // ---- 新增的动作表（帧宽都是 64，底部留白不同，轴心要分别算）----
        SliceGrid("Assets/Art/Character/Player-Run-Sheet.png",    640, 80, 80, 80, CHAR_PPU, "Run",    0.5f, 0.163f);
        SliceGrid("Assets/Art/Character/Player-Attack-Sheet.png", 768, 80, 96, 80, CHAR_PPU, "Attack", 0.5f, 0.200f);
        SliceGrid("Assets/Art/Character/Player-Jump-Sheet.png",   960, 64, 64, 64, CHAR_PPU, "Jump",   0.5f, 0.031f);
        SliceGrid("Assets/Art/Character/Player-Dead-Sheet.png",   640, 64, 80, 64, CHAR_PPU, "Dead",   0.5f, 0.250f);
        SliceGrid("Assets/Art/Character/Player-Block-Sheet.png",  256, 80, 64, 80, CHAR_PPU, "Block",  0.5f, 0.200f);

        // 野猪帧 48x32，底部没有留白 -> 轴心 0
        SliceGrid("Assets/Art/Mob/Boar-Idle-Sheet.png", 192, 32, 48, 32, CHAR_PPU, "BoarIdle", 0.5f, 0f);
        SliceGrid("Assets/Art/Mob/Boar-Hit-Sheet.png", 192, 32, 48, 32, CHAR_PPU, "BoarHit", 0.5f, 0f);
        SliceGrid("Assets/Art/Mob/Boar-Walk-Sheet.png", 288, 32, 48, 32, CHAR_PPU, "BoarWalk", 0.5f, 0f);
        // ---- 精英蜂 ----
        SliceGrid("Assets/Art/Mob/Bee-Fly-Sheet.png",    256, 64, 64, 64, CHAR_PPU, "BeeFly",    0.5f, 0.5f);
        SliceGrid("Assets/Art/Mob/Bee-Attack-Sheet.png", 256, 64, 64, 64, CHAR_PPU, "BeeAttack", 0.5f, 0.5f);
        SliceGrid("Assets/Art/Mob/Bee-Hit-Sheet.png",    256, 64, 64, 64, CHAR_PPU, "BeeHit",    0.5f, 0.5f);

        // ---- UI 九宫格 ----
        SetUISprite("Assets/Art/UI/UI_Panel.png",     new Vector4(16, 16, 16, 16));
        SetUISprite("Assets/Art/UI/UI_Wood.png",      new Vector4(12, 12, 12, 12));
        SetUISprite("Assets/Art/UI/UI_Btn_Red.png",   new Vector4(8, 8, 8, 8));
        SetUISprite("Assets/Art/UI/UI_Btn_Blue.png",  new Vector4(8, 8, 8, 8));
        SetUISprite("Assets/Art/UI/UI_Btn_Green.png", new Vector4(8, 8, 8, 8));
        SetUISprite("Assets/Art/UI/UI_Key.png", new Vector4(6, 6, 6, 6));

        // ---- 关卡门（32 PPU -> 1x2 单位）----
        SetSingle("Assets/Art/Level/Gate.png", CHAR_PPU);
        SetSingle("Assets/Art/FX/Warning.png", CHAR_PPU);
    }

    static TextureImporter GetImporter(string path, int ppu)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("导入器缺失: " + path); return null; }

        ti.textureType = TextureImporterType.Sprite;
        ti.spritePixelsPerUnit = ppu;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        return ti;
    }

    static void SetSingle(string path, int ppu)
    {
        TextureImporter ti = GetImporter(path, ppu);
        if (ti == null) return;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.SaveAndReimport();
    }

    static void SetUISprite(string path, Vector4 border)
    {
        TextureImporter ti = GetImporter(path, 100);
        if (ti == null) return;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spriteBorder = border;
        ti.SaveAndReimport();
    }
    static void SliceGrid(string path, int texW, int texH, int frameW, int frameH,
                          int ppu, string prefix, float pivotX, float pivotY)
    {
        TextureImporter ti = GetImporter(path, ppu);
        if (ti == null) return;

        ti.spriteImportMode = SpriteImportMode.Multiple;

        int cols = texW / frameW;
        int rows = texH / frameH;
        List<SpriteMetaData> metas = new List<SpriteMetaData>();

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                SpriteMetaData m = new SpriteMetaData();
                m.name = prefix + "_r" + r + "_c" + c;
                m.rect = new Rect(c * frameW, texH - (r + 1) * frameH, frameW, frameH);
                m.alignment = (int)SpriteAlignment.Custom;
                m.pivot = new Vector2(pivotX, pivotY);
                metas.Add(m);
            }
        }

        ti.spritesheet = metas.ToArray();
        ti.SaveAndReimport();
        Debug.Log("[DemoBuilder] 切片 " + path + " -> " + metas.Count + " 帧, 轴心=(" + pivotX + "," + pivotY + ")");
    }

    /// <summary>按顺序取一行的所有帧（命名 r0_c0, r0_c1 ...）。</summary>
    static Sprite[] LoadFrames(string path, string prefix, int count)
    {
        Sprite[] arr = new Sprite[count];
        for (int i = 0; i < count; i++)
            arr[i] = FindSprite(path, prefix + "_r0_c" + i);
        return arr;
    }
    static Sprite FindSprite(string path, string spriteName)
    {
        Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
        foreach (Object o in all)
        {
            Sprite s = o as Sprite;
            if (s != null && s.name == spriteName) return s;
        }
        Debug.LogWarning("找不到精灵: " + spriteName);
        return null;
    }

    // ================= 3. 光源修复 =================
    static void ConfigureGlobalLight()
    {
        List<int> ids = new List<int>();
        Object[] tmAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (tmAssets != null && tmAssets.Length > 0)
        {
            SerializedObject tso = new SerializedObject(tmAssets[0]);
            SerializedProperty layers = tso.FindProperty("m_SortingLayers");
            for (int i = 0; i < layers.arraySize; i++)
                ids.Add(layers.GetArrayElementAtIndex(i).FindPropertyRelative("uniqueID").intValue);
        }

        Light2D[] lights = Object.FindObjectsOfType<Light2D>(true);
        foreach (Light2D l in lights)
        {
            SerializedObject lso = new SerializedObject(l);
            SerializedProperty prop = lso.FindProperty("m_ApplyToSortingLayers");
            prop.arraySize = ids.Count;
            for (int i = 0; i < ids.Count; i++)
                prop.GetArrayElementAtIndex(i).intValue = ids[i];
            lso.ApplyModifiedProperties();
        }
        Debug.Log("[DemoBuilder] 光源生效排序层数量: " + ids.Count);
    }

    // ================= 4. 动画资源（一次生成）=================
    static PhysicsMaterial2D sZeroFriction;

    /// <summary>
    /// 零摩擦碰撞材质：防止角色"贴墙跳不起来"（默认摩擦 0.4 会把跳跃速度吃掉）。
    /// </summary>
    static PhysicsMaterial2D EnsureZeroFriction()
    {
        string path = "Assets/Settings/ZeroFriction.physicsMaterial2D";
        PhysicsMaterial2D mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (mat == null)
        {
            mat = new PhysicsMaterial2D("ZeroFriction");
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.friction = 0f;
        mat.bounciness = 0f;
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        sZeroFriction = mat;
        return mat;
    }
    static AnimatorController sPlayerCtrl, sBoarCtrl, sBeeCtrl;

    static void BuildAnimations()
    {
        // ---- 玩家 ----
        string animDir = "Assets/Animations/Player";
        if (!Directory.Exists(animDir)) { Directory.CreateDirectory(animDir); AssetDatabase.Refresh(); }

        Sprite[] idleFrames   = LoadFrames("Assets/Art/Character/Player-Idle-Sheet.png",   "PlayerIdle", 4);
        Sprite[] runFrames    = LoadFrames("Assets/Art/Character/Player-Run-Sheet.png",    "Run",        8);
        Sprite[] jumpFrames   = LoadFrames("Assets/Art/Character/Player-Jump-Sheet.png",   "Jump",       15);
        Sprite[] attackFrames = LoadFrames("Assets/Art/Character/Player-Attack-Sheet.png", "Attack",     8);
        Sprite[] deadFrames   = LoadFrames("Assets/Art/Character/Player-Dead-Sheet.png",   "Dead",       8);
        Sprite[] hitFrames    = new Sprite[] { deadFrames[0], deadFrames[1] };
        Sprite[] blockFrames  = LoadFrames("Assets/Art/Character/Player-Block-Sheet.png",  "Block",      4);

        AnimationClip clipIdle   = MakeClip(animDir + "/Idle.anim",   idleFrames,   10, true);
        AnimationClip clipRun    = MakeClip(animDir + "/Run.anim",    runFrames,    12, true);
        AnimationClip clipJump   = MakeClip(animDir + "/Jump.anim",   jumpFrames,   18, false);
        AnimationClip clipAttack = MakeClip(animDir + "/Attack.anim", attackFrames, 18, false);
        AnimationClip clipHit    = MakeClip(animDir + "/Hit.anim",    hitFrames,    18, false);
        AnimationClip clipDead   = MakeClip(animDir + "/Dead.anim",   deadFrames,   18, false);
        AnimationClip clipBlock  = MakeClip(animDir + "/Block.anim",  blockFrames,  12, false);   // 举盾一次，停住

        sPlayerCtrl = MakeController(clipIdle, clipRun, clipJump, clipAttack, clipHit, clipDead, clipBlock);

        // ---- 野猪 ----
        string boarDir = "Assets/Animations/Boar";
        if (!Directory.Exists(boarDir)) { Directory.CreateDirectory(boarDir); AssetDatabase.Refresh(); }

        Sprite[] boarIdleFrames = LoadFrames("Assets/Art/Mob/Boar-Idle-Sheet.png", "BoarIdle", 4);
        Sprite[] boarWalkFrames = LoadFrames("Assets/Art/Mob/Boar-Walk-Sheet.png", "BoarWalk", 6);
        Sprite[] boarHitFrames  = LoadFrames("Assets/Art/Mob/Boar-Hit-Sheet.png",  "BoarHit",  4);

        AnimationClip bIdle   = MakeClip(boarDir + "/Idle.anim",   boarIdleFrames, 10, true);
        AnimationClip bWalk   = MakeClip(boarDir + "/Walk.anim",   boarWalkFrames, 12, true);
        AnimationClip bHit    = MakeClip(boarDir + "/Hit.anim",    boarHitFrames,  18, false);
        AnimationClip bDead   = MakeClip(boarDir + "/Dead.anim",   boarHitFrames,  14, false);
        AnimationClip bCharge = MakeClip(boarDir + "/Charge.anim", boarWalkFrames, 26, true);

        sBoarCtrl = MakeBoarController(bIdle, bWalk, bCharge, bHit, bDead);

        // ---- 精英蜂 ----
        string beeDir = "Assets/Animations/Bee";
        if (!Directory.Exists(beeDir)) { Directory.CreateDirectory(beeDir); AssetDatabase.Refresh(); }

        Sprite[] beeFly = LoadFrames("Assets/Art/Mob/Bee-Fly-Sheet.png",    "BeeFly",    4);
        Sprite[] beeAtk = LoadFrames("Assets/Art/Mob/Bee-Attack-Sheet.png", "BeeAttack", 4);
        Sprite[] beeHit = LoadFrames("Assets/Art/Mob/Bee-Hit-Sheet.png",    "BeeHit",    4);

        AnimationClip clipFly  = MakeClip(beeDir + "/Fly.anim",    beeFly, 12, true);
        AnimationClip clipBAtk = MakeClip(beeDir + "/Attack.anim", beeAtk, 14, false);
        AnimationClip clipBHit = MakeClip(beeDir + "/Hit.anim",    beeHit, 14, false);
        AnimationClip clipBDead= MakeClip(beeDir + "/Dead.anim",   beeHit, 14, false);

        sBeeCtrl = MakeBeeController(clipFly, clipBAtk, clipBHit, clipBDead);
    }

    // ================= 4b. 搭单个关卡 =================
    static void BuildLevel(int level, InputActionAsset inputAsset)
    {
        UnityEngine.SceneManagement.Scene scene =
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");

        ConfigureGlobalLight();

        GameObject oldCanvas = GameObject.Find("Canvas");
        if (oldCanvas != null) Object.DestroyImmediate(oldCanvas);

        // ---------- 摄像机 ----------
        Camera cam = Camera.main;
        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.transform.position = new Vector3(0f, 2.5f, -10f);
        cam.backgroundColor = new Color(0.05f, 0.05f, 0.08f);

        // ---------- 背景 ----------
        Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Background/Background.png");
        GameObject bg = new GameObject("Background");
        bg.transform.position = new Vector3(0f, 2.5f, 0f);
        SpriteRenderer bgSr = bg.AddComponent<SpriteRenderer>();
        bgSr.sprite = bgSprite;
        bgSr.sortingLayerName = "Background";
        bgSr.sortingOrder = -10;

        // ---------- 地面 ----------
        GameObject gridGo = new GameObject("Grid");
        gridGo.AddComponent<Grid>();
        GameObject groundGo = new GameObject("Ground");
        groundGo.transform.SetParent(gridGo.transform, false);
        Tilemap tm = groundGo.AddComponent<Tilemap>();
        TilemapRenderer tmr = groundGo.AddComponent<TilemapRenderer>();
        tmr.sortingLayerName = "Ground";
        TilemapCollider2D groundCol = groundGo.AddComponent<TilemapCollider2D>();
        groundCol.sharedMaterial = sZeroFriction;

        TileBase dirt = MakeTile(FindSprite("Assets/Art/Tiles/Tiles.png", "Tiles_r0_c10"), "Assets/Tiles/Dirt.asset");
        TileBase grass = MakeTile(FindSprite("Assets/Art/Tiles/Tiles.png", "Tiles_r1_c1"), "Assets/Tiles/Grass.asset");

        for (int x = -12; x <= 12; x++)
        {
            tm.SetTile(new Vector3Int(x, -1, 0), grass);
            tm.SetTile(new Vector3Int(x, -2, 0), dirt);
            tm.SetTile(new Vector3Int(x, -3, 0), dirt);
        }

        // 每关地形不一样（出生点 x=-10 附近留空）；平台顶层用草皮
        if (level == 1)
        {
            // 教学关：从低到高的台阶，通向关卡门
            for (int x = 1; x <= 3; x++)  tm.SetTile(new Vector3Int(x, 0, 0), grass);   // 第1级
            for (int x = 4; x <= 6; x++)  tm.SetTile(new Vector3Int(x, 1, 0), grass);   // 第2级
            for (int x = 7; x <= 9; x++)  tm.SetTile(new Vector3Int(x, 2, 0), grass);   // 第3级
        }
        else if (level == 2)
        {
            // 野猪关：中间留出跑道，两端有高台
            for (int x = -7; x <= -5; x++) tm.SetTile(new Vector3Int(x, 1, 0), grass);
            for (int x = 1; x <= 3; x++)   tm.SetTile(new Vector3Int(x, 1, 0), grass);
            // 矮墙（x=7，两格高）：野猪会撞墙掉头，玩家要跳过去
            tm.SetTile(new Vector3Int(7, 0, 0), dirt);
            tm.SetTile(new Vector3Int(7, 1, 0), grass);
        }
        else
        {
            // 精英蜂关：整条地面保持空旷（方便拉扯），平台全部架在 y=2 高处
            for (int x = -8; x <= -6; x++) tm.SetTile(new Vector3Int(x, 2, 0), grass);
            for (int x = -3; x <= -1; x++) tm.SetTile(new Vector3Int(x, 2, 0), grass);
            for (int x = 2; x <= 4; x++)   tm.SetTile(new Vector3Int(x, 2, 0), grass);
            for (int x = 7; x <= 9; x++)   tm.SetTile(new Vector3Int(x, 2, 0), grass);
        }

                // 安全检查：出生点附近不能有瓦片挡路
        for (int cx = -11; cx <= -9; cx++)
            for (int cy = 0; cy <= 1; cy++)
                if (tm.GetTile(new Vector3Int(cx, cy, 0)) != null)
                    Debug.LogWarning("[DemoBuilder] ⚠ 出生点附近有瓦片 (" + cx + "," + cy + ")，玩家会卡住");
        // ---------- 主角 ----------
        Sprite playerSprite = FindSprite("Assets/Art/Character/Player-Idle-Sheet.png", "PlayerIdle_r0_c0");
        GameObject player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = new Vector3(-10f, 0f, 0f);   // 出生在空地，别卡进平台

        SpriteRenderer pSr = player.AddComponent<SpriteRenderer>();
        pSr.sprite = playerSprite;
        pSr.sortingLayerName = "Character";
        pSr.sortingOrder = 10;

        Rigidbody2D pRb = player.AddComponent<Rigidbody2D>();
        pRb.gravityScale = 3f;
        pRb.freezeRotation = true;
        pRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CapsuleCollider2D pCol = player.AddComponent<CapsuleCollider2D>();
        pCol.direction = CapsuleDirection2D.Vertical;
        pCol.size = new Vector2(0.5f, 1.1f);   // 受击判定缩小
        pCol.offset = new Vector2(0f, 0.55f);
        pCol.sharedMaterial = sZeroFriction;   // ★ 零摩擦：贴墙也能跳起来

        PlayerController pc = player.AddComponent<PlayerController>();
        pc.moveSpeed = 5f;
        pc.blockMoveSpeed = 1.6f;
        pc.jumpForce = 14f;   // 重力 3 -> 跳约 3.33 格（跳上 y=2 平台要 3.0，留 0.3 余量）
        pc.attackDuration = 0.45f;
        pc.knockbackForce = 6f;
        pc.attackDamage = 10;

        // 盾牌削弱版
        pc.maxGuard = 100f;
        pc.guardRegen = 14f;
        pc.guardRegenDelay = 1.2f;
        pc.guardHoldDrain = 26f;
        pc.guardHitCost = 45f;
        pc.guardBreakTime = 2f;

        PlayerHealth ph = player.AddComponent<PlayerHealth>();
        ph.maxHp = 20;
        ph.damagePerHit = 5;
        ph.invincibleTime = 1f;
        ph.killY = -8f;
        ph.blockStunTime = 0.8f;

        PlayerInput pi = player.AddComponent<PlayerInput>();
        pi.actions = inputAsset;
        pi.defaultActionMap = "Player";
        pi.notificationBehavior = PlayerNotifications.SendMessages;
        pi.neverAutoSwitchControlSchemes = true;

        // ⚠️ 关键：pi.actions = asset 在编辑器脚本里不会序列化到 m_Actions，必须用 SerializedObject 写
        SerializedObject piso = new SerializedObject(pi);
        SerializedProperty actProp = piso.FindProperty("m_Actions");
        if (actProp != null)
        {
            actProp.objectReferenceValue = inputAsset;
            piso.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            Debug.LogWarning("[DemoBuilder] 找不到 PlayerInput.m_Actions 字段");
        }

        pc.playerInput = pi;
        pc.actions = inputAsset;

        Animator anim = player.AddComponent<Animator>();
        anim.runtimeAnimatorController = sPlayerCtrl;

        PlayerAnimator pa = player.AddComponent<PlayerAnimator>();
        pa.animator = anim;

        CameraFollow follow = cam.gameObject.GetComponent<CameraFollow>();
        if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow>();
        follow.target = player.transform;
        follow.smooth = 4f;
        follow.offset = new Vector3(0f, 2.5f, -10f);
        cam.transform.position = player.transform.position + follow.offset;   // 一开始就居中

        // ---------- 敌人 ----------
        if (level == 2) CreateBoar();
        if (level == 3) CreateBee();

        // ---------- 关卡门 ----------
        if (level < 3) CreateGate(level);

        // ---------- 界面 ----------
        string objOpen, objClear;
        if (level == 1)
        {
            objOpen  = "往右走，进入发光的门";
            objClear = "往右走，进入发光的门 →";
        }
        else if (level == 2)
        {
            objOpen  = "击败野猪";
            objClear = "门已开启 - 往右走 →";
        }
        else
        {
            objOpen  = "击败精英蜂";
            objClear = "所有敌人已击败！";
        }

        BuildUI(ph, pc, objOpen, objClear, level == 1, level == 3);

        // ---------- 保存 ----------
        string scenePath = "Assets/Scenes/Level_" + level + ".unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        Debug.Log("[DemoBuilder] 关卡已保存: " + scenePath);
    }

    static void CreateBoar()
    {
        GameObject enemy = new GameObject("Enemy_Boar");
        enemy.tag = "Enemy";
        enemy.transform.position = new Vector3(3f, 0f, 0f);

        SpriteRenderer eSr = enemy.AddComponent<SpriteRenderer>();
        eSr.sprite = FindSprite("Assets/Art/Mob/Boar-Idle-Sheet.png", "BoarIdle_r0_c0");
        eSr.sortingLayerName = "Character";
        eSr.sortingOrder = 5;

        Rigidbody2D eRb = enemy.AddComponent<Rigidbody2D>();
        eRb.bodyType = RigidbodyType2D.Kinematic;

        BoxCollider2D eCol = enemy.AddComponent<BoxCollider2D>();
        eCol.size = new Vector2(1.1f, 0.7f);
        eCol.offset = new Vector2(0f, 0.35f);

        EnemyPatrol patrol = enemy.AddComponent<EnemyPatrol>();
        patrol.speed = 1.5f;
        patrol.leftX = 0f;
        patrol.rightX = 7f;
        patrol.detectRange = 5f;
        patrol.chargeSpeed = 8f;
        patrol.windupTime = 0.45f;
        patrol.chargeTime = 0.45f;
        patrol.recoverTime = 0.8f;
        patrol.damageNormal = 5;
        patrol.damageCharge = 10;

        // 头顶预警感叹号
        GameObject wGo = new GameObject("Warning");
        wGo.transform.SetParent(enemy.transform, false);
        wGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        SpriteRenderer wsr = wGo.AddComponent<SpriteRenderer>();
        wsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FX/Warning.png");
        wsr.sortingLayerName = "Foreground";
        wsr.sortingOrder = 20;
        wsr.enabled = false;
        patrol.warning = wsr;

        Animator anim = enemy.AddComponent<Animator>();
        anim.runtimeAnimatorController = sBoarCtrl;

        EnemyHealth eh = enemy.AddComponent<EnemyHealth>();
        eh.maxHp = 30;
        eh.contactDamage = 5;
        eh.vanishTime = 0.30f;
        eh.animator = anim;
    }

    static void CreateBee()
    {
        GameObject bee = new GameObject("Enemy_EliteBee");
        bee.tag = "Enemy";
        bee.transform.position = new Vector3(4f, 3.5f, 0f);
        bee.transform.localScale = new Vector3(1.25f, 1.25f, 1f);

        SpriteRenderer bSr = bee.AddComponent<SpriteRenderer>();
        bSr.sprite = FindSprite("Assets/Art/Mob/Bee-Fly-Sheet.png", "BeeFly_r0_c0");
        bSr.sortingLayerName = "Character";
        bSr.sortingOrder = 6;

        Rigidbody2D bRb = bee.AddComponent<Rigidbody2D>();
        bRb.bodyType = RigidbodyType2D.Kinematic;
        bRb.gravityScale = 0f;

        BoxCollider2D bCol = bee.AddComponent<BoxCollider2D>();
        bCol.isTrigger = true;                 // ★ 不推人，只做伤害判定
        bCol.size = new Vector2(0.8f, 0.6f);   // ★ 缩小碰撞箱

        Animator bAnim = bee.AddComponent<Animator>();
        bAnim.runtimeAnimatorController = sBeeCtrl;

        EliteBee eb = bee.AddComponent<EliteBee>();
        eb.animator = bAnim;
        eb.moveSpeed = 3.2f;        // 加强：追得更紧
        eb.attackRange = 2.8f;
        eb.attackCooldown = 1.15f;  // 攻击更频繁
        eb.windupTime = 0.42f;
        eb.attackDuration = 0.4f;
        eb.lungeSpeed = 11f;

        // 头顶预警感叹号
        GameObject bwGo = new GameObject("Warning");
        bwGo.transform.SetParent(bee.transform, false);
        bwGo.transform.localPosition = new Vector3(0f, 0.75f, 0f);
        SpriteRenderer bwsr = bwGo.AddComponent<SpriteRenderer>();
        bwsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FX/Warning.png");
        bwsr.sortingLayerName = "Foreground";
        bwsr.sortingOrder = 20;
        bwsr.enabled = false;
        eb.warning = bwsr;

        EnemyHealth bHealth = bee.AddComponent<EnemyHealth>();
        bHealth.maxHp = 80;            // 加强：8 刀
        bHealth.contactDamage = 9;
        bHealth.vanishTime = 0.30f;
        bHealth.animator = bAnim;
    }

    static void CreateGate(int level)
    {
        Sprite gateSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Level/Gate.png");
        GameObject gate = new GameObject("LevelGate");
        gate.transform.position = new Vector3(10.5f, 1f, 0f);

        SpriteRenderer gsr = gate.AddComponent<SpriteRenderer>();
        gsr.sprite = gateSprite;
        gsr.sortingLayerName = "Character";
        gsr.sortingOrder = 0;
        gsr.color = new Color(0.45f, 0.95f, 1f, 0.9f);

        BoxCollider2D gcol = gate.AddComponent<BoxCollider2D>();
        gcol.isTrigger = true;
        gcol.size = new Vector2(1.2f, 2f);

        LevelGate lg = gate.AddComponent<LevelGate>();
        lg.nextScene = "Level_" + (level + 1);
        lg.requiresClear = (level >= 2);
        lg.visual = gsr;
    }
    // ================= 5. UI =================
    static void BuildUI(PlayerHealth health, PlayerController controller, string objOpen, string objClear, bool showStart, bool isFinal)
    {
        // ---- EventSystem（按钮点击用）----
        GameObject oldEs = GameObject.Find("EventSystem");
        if (oldEs != null) Object.DestroyImmediate(oldEs);
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        GameObject canvasGo = new GameObject("Canvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Chinese.ttf");
        Font fontBold = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Chinese-Bold.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fontBold == null) fontBold = font;

        Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_Panel.png");
        Sprite woodSprite  = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_Wood.png");
        Sprite brownBar    = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_Btn_Red.png");
        Sprite btnBlue     = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_Btn_Blue.png");
        Sprite btnRed      = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_Btn_Red.png");
        Sprite btnGreen    = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_Btn_Green.png");
        Sprite keySprite   = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_Key.png");

        // ============ 血条 ============
        RectTransform hpBar = MakePanel(canvasGo.transform, "HPBar", brownBar, new Vector2(480f, 64f), Vector2.zero);
        Place(hpBar, new Vector2(0f, 1f), new Vector2(36f, -32f), new Vector2(480f, 64f));

        RectTransform hpBg = MakeImage(hpBar, "HPBar_BG", new Color(0.08f, 0.06f, 0.05f, 0.96f));
        Place(hpBg, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(292f, 28f));

        RectTransform fill = MakeImage(hpBar, "HPBar_Fill", new Color(1f, 0.88f, 0.15f, 1f));
        Place(fill, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(292f, 28f));

        Text hpText = MakeText(hpBar, "HPText", fontBold, 30, Color.white, TextAnchor.MiddleRight);
        Place(hpText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(140f, 40f));
        hpText.text = "20 / 20";
        AddShadow(hpText, new Color(0f, 0f, 0f, 0.6f), new Vector2(2f, -2f));

        // ============ 格挡耐力条 ============
        RectTransform guardBg = MakeImage(canvasGo.transform, "GuardBar_BG", new Color(0.07f, 0.09f, 0.12f, 0.92f));
        Place(guardBg, new Vector2(0f, 1f), new Vector2(48f, -104f), new Vector2(320f, 16f));

        RectTransform guardFill = MakeImage(guardBg, "GuardBar_Fill", new Color(0.45f, 0.75f, 1f, 1f));
        guardFill.anchorMin = new Vector2(0f, 0.5f);
        guardFill.anchorMax = new Vector2(0f, 0.5f);
        guardFill.pivot = new Vector2(0f, 0.5f);
        guardFill.anchoredPosition = new Vector2(3f, 0f);
        guardFill.sizeDelta = new Vector2(314f, 10f);

        Text guardLabel = MakeText(canvasGo.transform, "GuardLabel", font, 18, new Color(0.8f, 0.92f, 1f), TextAnchor.MiddleLeft);
        Place(guardLabel.rectTransform, new Vector2(0f, 1f), new Vector2(376f, -93f), new Vector2(120f, 26f));
        guardLabel.text = "格挡";
        AddShadow(guardLabel, new Color(0f, 0f, 0f, 0.7f), new Vector2(2f, -2f));

        // ============ 任务目标 ============
        RectTransform questPanel = MakePanel(canvasGo.transform, "QuestPanel", panelSprite, new Vector2(640f, 116f), Vector2.zero);
        Place(questPanel, new Vector2(1f, 1f), new Vector2(-36f, -32f), new Vector2(640f, 116f));

        Text qHeader = MakeText(questPanel, "QuestHeader", fontBold, 20, new Color(0.55f, 0.16f, 0.08f), TextAnchor.UpperLeft);
        Place(qHeader.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -14f), new Vector2(580f, 28f));
        qHeader.text = "任务目标";

        Text questText = MakeText(questPanel, "QuestText", font, 28, new Color(0.18f, 0.13f, 0.07f), TextAnchor.UpperLeft);
        Place(questText.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -48f), new Vector2(590f, 60f));
        questText.text = objOpen;

        // ============ 开始界面 ============
        RectTransform startPanel = MakeImage(canvasGo.transform, "StartPanel", new Color(0f, 0f, 0f, 0.88f));
        Stretch(startPanel);

        RectTransform startBox = MakePanel(startPanel, "StartBox", panelSprite, new Vector2(1000f, 740f), Vector2.zero);

        Text title = MakeText(startBox, "Title", fontBold, 84, new Color(0.20f, 0.14f, 0.06f), TextAnchor.MiddleCenter);
        PlaceCenter(title.rectTransform, new Vector2(0f, 250f), new Vector2(950f, 120f));
        title.text = "勇士传说";
        AddShadow(title, new Color(0f, 0f, 0f, 0.22f), new Vector2(4f, -4f));

        Text subtitle = MakeText(startBox, "Subtitle", font, 32, new Color(0.36f, 0.27f, 0.15f), TextAnchor.MiddleCenter);
        PlaceCenter(subtitle.rectTransform, new Vector2(0f, 165f), new Vector2(900f, 46f));
        subtitle.text = "—— 2D 动作小演示 ——";

        RectTransform divider = MakeImage(startBox, "Divider", new Color(0.36f, 0.27f, 0.15f, 0.5f));
        PlaceCenter(divider, new Vector2(0f, 128f), new Vector2(820f, 3f));

        string[] keys = { "A / D", "空格", "J", "K", "ESC" };
        string[] descs = { "移动", "跳跃", "攻击", "格挡", "暂停" };

        for (int i = 0; i < keys.Length; i++)
        {
            float y = 70f - i * 56f;

            RectTransform cap = MakePanel(startBox, "Key_" + i, keySprite, new Vector2(150f, 44f), new Vector2(-230f, y));
            Text kt = MakeText(cap, "KeyLabel", fontBold, 24, Color.white, TextAnchor.MiddleCenter);
            Stretch(kt.rectTransform);
            kt.text = keys[i];

            Text desc = MakeText(startBox, "Desc_" + i, font, 30, new Color(0.22f, 0.16f, 0.08f), TextAnchor.MiddleLeft);
            PlaceCenter(desc.rectTransform, new Vector2(70f, y), new Vector2(340f, 44f));
            desc.text = descs[i];
        }

        Text pressAnyKey = MakeText(startBox, "PressAnyKey", fontBold, 46, new Color(0.22f, 0.15f, 0.07f), TextAnchor.MiddleCenter);
        PlaceCenter(pressAnyKey.rectTransform, new Vector2(0f, -250f), new Vector2(900f, 80f));
        pressAnyKey.text = "按任意键开始";
        AddShadow(pressAnyKey, new Color(0f, 0f, 0f, 0.25f), new Vector2(3f, -3f));

        Text footer = MakeText(startBox, "Footer", font, 20, new Color(0.42f, 0.34f, 0.20f), TextAnchor.MiddleCenter);
        PlaceCenter(footer.rectTransform, new Vector2(0f, -330f), new Vector2(900f, 30f));
        footer.text = "试玩版 v1.0";
        startPanel.gameObject.SetActive(false);

        // ============ 暂停界面 ============
        RectTransform pausePanel = MakeImage(canvasGo.transform, "PausePanel", new Color(0f, 0f, 0f, 0.76f));
        Stretch(pausePanel);

        RectTransform pauseBox = MakePanel(pausePanel, "PauseBox", panelSprite, new Vector2(780f, 620f), Vector2.zero);

        Text pauseTitle = MakeText(pauseBox, "PauseTitle", fontBold, 92, new Color(0.20f, 0.14f, 0.06f), TextAnchor.MiddleCenter);
        PlaceCenter(pauseTitle.rectTransform, new Vector2(0f, 200f), new Vector2(700f, 120f));
        pauseTitle.text = "暂停";
        AddShadow(pauseTitle, new Color(0f, 0f, 0f, 0.2f), new Vector2(3f, -3f));

        Text pauseHint = MakeText(pauseBox, "PauseHint", font, 28, new Color(0.38f, 0.30f, 0.18f), TextAnchor.MiddleCenter);
        PlaceCenter(pauseHint.rectTransform, new Vector2(0f, 120f), new Vector2(700f, 40f));
        pauseHint.text = "按 Esc 继续游戏";

        Button resumeBtn = MakeButton(pauseBox, "ResumeButton", "继续", btnGreen, fontBold, new Vector2(0f, 20f), new Vector2(420f, 92f), Color.white);
        Button pauseRestartBtn = MakeButton(pauseBox, "RestartButton", "重新开始", btnBlue, fontBold, new Vector2(0f, -95f), new Vector2(420f, 92f), Color.white);
        Button pauseMenuBtn = MakeButton(pauseBox, "MenuButton", "返回主菜单", btnRed, fontBold, new Vector2(0f, -210f), new Vector2(420f, 92f), Color.white);

        AddShadow(resumeBtn.GetComponentInChildren<Text>(), new Color(0f, 0f, 0f, 0.5f), new Vector2(2f, -2f));
        AddShadow(pauseRestartBtn.GetComponentInChildren<Text>(), new Color(0f, 0f, 0f, 0.5f), new Vector2(2f, -2f));
        AddShadow(pauseMenuBtn.GetComponentInChildren<Text>(), new Color(0f, 0f, 0f, 0.5f), new Vector2(2f, -2f));
        pausePanel.gameObject.SetActive(false);

        // ============ Game Over ============
        RectTransform gameOverPanel = MakeImage(canvasGo.transform, "GameOverPanel", Color.black);
        Stretch(gameOverPanel);

        Text goText = MakeText(gameOverPanel, "GameOverText", fontBold, 140, new Color(1f, 0.35f, 0.3f), TextAnchor.MiddleCenter);
        PlaceCenter(goText.rectTransform, new Vector2(0f, 160f), new Vector2(1500f, 210f));
        goText.text = "游戏结束";
        AddShadow(goText, new Color(0f, 0f, 0f, 0.8f), new Vector2(6f, -6f));

        Text goHint = MakeText(gameOverPanel, "GameOverHint", font, 34, new Color(0.85f, 0.85f, 0.85f), TextAnchor.MiddleCenter);
        PlaceCenter(goHint.rectTransform, new Vector2(0f, 45f), new Vector2(1500f, 50f));
        goHint.text = "血量归零 —— 按 R 键重试";

        Button retryBtn = MakeButton(gameOverPanel, "RetryButton", "重试", btnBlue, fontBold, new Vector2(0f, -80f), new Vector2(400f, 96f), Color.white);
        Button goMenuBtn = MakeButton(gameOverPanel, "MenuButton", "返回主菜单", btnRed, fontBold, new Vector2(0f, -200f), new Vector2(400f, 96f), Color.white);

        AddShadow(retryBtn.GetComponentInChildren<Text>(), new Color(0f, 0f, 0f, 0.5f), new Vector2(2f, -2f));
        AddShadow(goMenuBtn.GetComponentInChildren<Text>(), new Color(0f, 0f, 0f, 0.5f), new Vector2(2f, -2f));
        gameOverPanel.gameObject.SetActive(false);

        // ============ 胜利结算 ============
        RectTransform victoryPanel = MakeImage(canvasGo.transform, "VictoryPanel", new Color(0f, 0f, 0f, 0.9f));
        Stretch(victoryPanel);

        RectTransform vicBox = MakePanel(victoryPanel, "VictoryBox", panelSprite, new Vector2(1000f, 720f), Vector2.zero);

        Text vicTitle = MakeText(vicBox, "VictoryTitle", fontBold, 120, new Color(0.20f, 0.14f, 0.06f), TextAnchor.MiddleCenter);
        PlaceCenter(vicTitle.rectTransform, new Vector2(0f, 230f), new Vector2(940f, 150f));
        vicTitle.text = "胜利";
        AddShadow(vicTitle, new Color(0f, 0f, 0f, 0.22f), new Vector2(4f, -4f));

        Text vicSub = MakeText(vicBox, "VictorySubtitle", font, 34, new Color(0.32f, 0.24f, 0.13f), TextAnchor.MiddleCenter);
        PlaceCenter(vicSub.rectTransform, new Vector2(0f, 130f), new Vector2(940f, 50f));
        vicSub.text = "所有敌人已击败！";

        Text vicStats = MakeText(vicBox, "VictoryStats", font, 30, new Color(0.26f, 0.19f, 0.10f), TextAnchor.MiddleCenter);
        PlaceCenter(vicStats.rectTransform, new Vector2(0f, 30f), new Vector2(940f, 90f));
        vicStats.text = "用时   00:00\n受到伤害   0";

        Button vicRetryBtn = MakeButton(vicBox, "PlayAgainButton", "再玩一次", btnGreen, fontBold, new Vector2(0f, -110f), new Vector2(460f, 100f), Color.white);
        Button vicMenuBtn = MakeButton(vicBox, "MenuButton", "返回主菜单", btnRed, fontBold, new Vector2(0f, -235f), new Vector2(460f, 100f), Color.white);

        AddShadow(vicRetryBtn.GetComponentInChildren<Text>(), new Color(0f, 0f, 0f, 0.5f), new Vector2(2f, -2f));
        AddShadow(vicMenuBtn.GetComponentInChildren<Text>(), new Color(0f, 0f, 0f, 0.5f), new Vector2(2f, -2f));
        victoryPanel.gameObject.SetActive(false);

        // ============ GameUI 接线 ============
        GameUI ui = canvasGo.AddComponent<GameUI>();
        ui.player = health;
        ui.controller = controller;
        ui.guardFill = guardFill;
        ui.hpFill = fill;
        ui.hpText = hpText;
        ui.questText = questText;
        ui.victoryStatsText = vicStats;
        ui.startPanel = startPanel.gameObject;
        ui.pausePanel = pausePanel.gameObject;
        ui.gameOverPanel = gameOverPanel.gameObject;
        ui.victoryPanel = victoryPanel.gameObject;
        ui.pressAnyKeyText = pressAnyKey;
        ui.resumeButton = resumeBtn;
        ui.pauseRestartButton = pauseRestartBtn;
        ui.pauseMenuButton = pauseMenuBtn;
        ui.gameOverRetryButton = retryBtn;
        ui.gameOverMenuButton = goMenuBtn;
        ui.victoryRetryButton = vicRetryBtn;
        ui.victoryMenuButton = vicMenuBtn;
        ui.showStartPanel = showStart;
        ui.isFinalLevel = isFinal;
        ui.objectiveOpen = objOpen;
        ui.objectiveClear = objClear;
        ui.firstScene = "Level_1";

        Debug.Log("[DemoBuilder] UI 已生成");
    }

    static void AddShadow(Text t, Color color, Vector2 dist)
    {
        if (t == null) return;
        Shadow s = t.gameObject.AddComponent<Shadow>();
        s.effectColor = color;
        s.effectDistance = dist;
    }

    static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static void PlaceCenter(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static RectTransform MakePanel(Transform parent, string name, Sprite sprite, Vector2 size, Vector2 pos)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = Color.white;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static Button MakeButton(Transform parent, string name, string label, Sprite sprite, Font font,
                             Vector2 pos, Vector2 size, Color textColor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = Color.white;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        Text t = MakeText(go.transform, "Label", font, 40, textColor, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform);
        t.text = label;

        return btn;
    }
    static RectTransform MakeImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return go.GetComponent<RectTransform>();
    }

    static Text MakeText(Transform parent, string name, Font font, int size, Color color, TextAnchor anchor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Text t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    /// <summary>
    /// 生成 / 覆盖 PlayerControls.inputactions 资源。
    /// 先用手写 API 构造，再 ToJson 写出，保证格式一定合法。
    /// 生成后在 Project 窗口双击就能看到，可在 Inspector 里改键位。
    /// </summary>
    static InputActionAsset CreateInputAsset()
    {
        string path = "Assets/Settings/PlayerControls.inputactions";

        InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
        InputActionMap map = asset.AddActionMap("Player");

        // ---- Move：一维轴，A/D 和 ←/→ 两组绑定 ----
        InputAction move = map.AddAction("Move", InputActionType.Value, null, null, null, null, "Axis");
        move.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/a")
            .With("Positive", "<Keyboard>/d");
        move.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/leftArrow")
            .With("Positive", "<Keyboard>/rightArrow");

        // ---- Jump：空格 ----
        InputAction jump = map.AddAction("Jump", InputActionType.Button, null, null, null, null, "Button");
        jump.AddBinding("<Keyboard>/space");

        // ---- Attack：J ----
        InputAction attack = map.AddAction("Attack", InputActionType.Button, null, null, null, null, "Button");
        attack.AddBinding("<Keyboard>/j");

        // ---- Block：K ----
        InputAction block = map.AddAction("Block", InputActionType.Button, null, null, null, null, "Button");
        block.AddBinding("<Keyboard>/k");

        File.WriteAllText(path, asset.ToJson());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        InputActionAsset loaded = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
        Debug.Log("[DemoBuilder] 输入资源已生成: " + path);
        return loaded;
    }
    /// <summary>用一串 Sprite 生成一个动画片段（.anim），可在 Animation 窗口里编辑。</summary>
    static AnimationClip MakeClip(string path, Sprite[] frames, int fps, bool loop)
    {
        AnimationClip clip = new AnimationClip();
        clip.frameRate = fps;

        EditorCurveBinding binding = new EditorCurveBinding();
        binding.type = typeof(SpriteRenderer);
        binding.path = "";                 // 相对 Animator 所在物体
        binding.propertyName = "m_Sprite";

        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            keys[i] = new ObjectReferenceKeyframe();
            keys[i].time = i / (float)fps;
            keys[i].value = frames[i];
        }
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    /// <summary>生成状态机：Idle / Run / Jump / Attack / Hit / Dead 六态 + 转换条件。</summary>
    static AnimatorController MakeController(AnimationClip idle, AnimationClip run, AnimationClip jump,
                                             AnimationClip attack, AnimationClip hit, AnimationClip dead,
                                             AnimationClip block)
    {
        string path = "Assets/Animations/Player/Player.controller";
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);

        // ---- 参数（在 Animator 窗口的 Parameters 面板里能看到）----
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("IsBlocking", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        AnimatorState stIdle   = sm.AddState("Idle");   stIdle.motion   = idle;
        AnimatorState stRun    = sm.AddState("Run");    stRun.motion    = run;
        AnimatorState stJump   = sm.AddState("Jump");   stJump.motion   = jump;
        AnimatorState stAttack = sm.AddState("Attack"); stAttack.motion = attack;
        AnimatorState stHit    = sm.AddState("Hit");    stHit.motion    = hit;
        AnimatorState stDead   = sm.AddState("Dead");   stDead.motion   = dead;
        AnimatorState stBlock  = sm.AddState("Block");  stBlock.motion  = block;

        sm.defaultState = stIdle;
        stIdle.writeDefaultValues = true;

        // ---- Idle <-> Run ----
        AnimatorStateTransition tr = stIdle.AddTransition(stRun);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBlocking");

        tr = stRun.AddTransition(stIdle);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // ---- 离地 -> Jump ----
        tr = stIdle.AddTransition(stJump);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

        tr = stRun.AddTransition(stJump);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

        // ---- 落地 -> Idle / Run ----
        tr = stJump.AddTransition(stIdle);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
        tr.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        tr = stJump.AddTransition(stRun);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
        tr.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        // ---- 格挡 ----
        tr = stIdle.AddTransition(stBlock);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.If, 0f, "IsBlocking");

        tr = stRun.AddTransition(stBlock);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.If, 0f, "IsBlocking");

        tr = stBlock.AddTransition(stIdle);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBlocking");

        // ---- 任意状态 -> 死亡（优先级最高，先加）----
        AnimatorStateTransition anyDead = sm.AddAnyStateTransition(stDead);
        anyDead.hasExitTime = false; anyDead.duration = 0f; anyDead.canTransitionToSelf = false;
        anyDead.AddCondition(AnimatorConditionMode.If, 0f, "Dead");

        // ---- 任意状态 -> 受击 ----
        AnimatorStateTransition anyHit = sm.AddAnyStateTransition(stHit);
        anyHit.hasExitTime = false; anyHit.duration = 0f; anyHit.canTransitionToSelf = false;
        anyHit.AddCondition(AnimatorConditionMode.If, 0f, "Hit");

        // ---- 任意状态 -> 攻击 ----
        AnimatorStateTransition anyAttack = sm.AddAnyStateTransition(stAttack);
        anyAttack.hasExitTime = false; anyAttack.duration = 0f; anyAttack.canTransitionToSelf = false;
        anyAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

        // ---- 攻击 / 受击 播完自动回 Idle ----
        tr = stAttack.AddTransition(stIdle);
        tr.hasExitTime = true; tr.exitTime = 1f; tr.duration = 0f;

        tr = stHit.AddTransition(stIdle);
        tr.hasExitTime = true; tr.exitTime = 1f; tr.duration = 0f;

        AssetDatabase.SaveAssets();
        Debug.Log("[DemoBuilder] 动画控制器已生成: " + path);
        return ctrl;
    }
    /// <summary>野猪状态机：Idle / Walk / Hit / Dead。</summary>
    static AnimatorController MakeBoarController(AnimationClip idle, AnimationClip walk, AnimationClip charge,
                                                 AnimationClip hit, AnimationClip dead)
    {
        string path = "Assets/Animations/Boar/Boar.controller";
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);

        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Charging", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        AnimatorState stIdle = sm.AddState("Idle"); stIdle.motion = idle;
        AnimatorState stWalk = sm.AddState("Walk"); stWalk.motion = walk;
        AnimatorState stCharge = sm.AddState("Charge"); stCharge.motion = charge;
        AnimatorState stHit  = sm.AddState("Hit");  stHit.motion  = hit;
        AnimatorState stDead = sm.AddState("Dead"); stDead.motion = dead;

        sm.defaultState = stIdle;
        stIdle.writeDefaultValues = true;

        // Idle <-> Walk
        AnimatorStateTransition tr = stIdle.AddTransition(stWalk);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        tr = stWalk.AddTransition(stIdle);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // ---- 冲撞 ----
        tr = stIdle.AddTransition(stCharge);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.If, 0f, "Charging");

        tr = stWalk.AddTransition(stCharge);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.If, 0f, "Charging");

        tr = stCharge.AddTransition(stWalk);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "Charging");
        tr.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        tr = stCharge.AddTransition(stIdle);
        tr.hasExitTime = false; tr.duration = 0f;
        tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "Charging");
        tr.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // 任意 -> Dead（优先级最高）
        AnimatorStateTransition anyDead = sm.AddAnyStateTransition(stDead);
        anyDead.hasExitTime = false; anyDead.duration = 0f; anyDead.canTransitionToSelf = false;
        anyDead.AddCondition(AnimatorConditionMode.If, 0f, "Dead");

        // 任意 -> Hit
        AnimatorStateTransition anyHit = sm.AddAnyStateTransition(stHit);
        anyHit.hasExitTime = false; anyHit.duration = 0f; anyHit.canTransitionToSelf = false;
        anyHit.AddCondition(AnimatorConditionMode.If, 0f, "Hit");

        // Hit 播完回 Idle
        tr = stHit.AddTransition(stIdle);
        tr.hasExitTime = true; tr.exitTime = 1f; tr.duration = 0f;

        AssetDatabase.SaveAssets();
        Debug.Log("[DemoBuilder] 野猪动画控制器已生成: " + path);
        return ctrl;
    }
    /// <summary>格挡动画：循环播放待机两帧（没有专门的格挡素材，举剑姿势 + 蓝色描边由脚本控制）。</summary>
    static AnimationClip MakeBlockClip(string path, Sprite[] idleFrames)
    {
        Sprite[] frames = new Sprite[] { idleFrames[0], idleFrames[1] };
        return MakeClip(path, frames, 4, true);
    }

    /// <summary>精英蜂状态机：Fly / Attack / Hit / Dead。</summary>
    static AnimatorController MakeBeeController(AnimationClip fly, AnimationClip attack,
                                                AnimationClip hit, AnimationClip dead)
    {
        string path = "Assets/Animations/Bee/Bee.controller";
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);

        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        AnimatorState stFly    = sm.AddState("Fly");    stFly.motion    = fly;
        AnimatorState stAttack = sm.AddState("Attack"); stAttack.motion = attack;
        AnimatorState stHit    = sm.AddState("Hit");    stHit.motion    = hit;
        AnimatorState stDead   = sm.AddState("Dead");   stDead.motion   = dead;

        sm.defaultState = stFly;
        stFly.writeDefaultValues = true;

        AnimatorStateTransition anyDead = sm.AddAnyStateTransition(stDead);
        anyDead.hasExitTime = false; anyDead.duration = 0f; anyDead.canTransitionToSelf = false;
        anyDead.AddCondition(AnimatorConditionMode.If, 0f, "Dead");

        AnimatorStateTransition anyHit = sm.AddAnyStateTransition(stHit);
        anyHit.hasExitTime = false; anyHit.duration = 0f; anyHit.canTransitionToSelf = false;
        anyHit.AddCondition(AnimatorConditionMode.If, 0f, "Hit");

        AnimatorStateTransition anyAtk = sm.AddAnyStateTransition(stAttack);
        anyAtk.hasExitTime = false; anyAtk.duration = 0f; anyAtk.canTransitionToSelf = false;
        anyAtk.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

        AnimatorStateTransition tr = stAttack.AddTransition(stFly);
        tr.hasExitTime = true; tr.exitTime = 1f; tr.duration = 0f;

        tr = stHit.AddTransition(stFly);
        tr.hasExitTime = true; tr.exitTime = 1f; tr.duration = 0f;

        AssetDatabase.SaveAssets();
        Debug.Log("[DemoBuilder] 精英蜂动画控制器已生成: " + path);
        return ctrl;
    }
    static TileBase MakeTile(Sprite s, string path)
    {
        Tile existing = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (existing != null)
        {
            existing.sprite = s;
            existing.color = Color.white;
            existing.colliderType = Tile.ColliderType.Grid;
            EditorUtility.SetDirty(existing);
            return existing;
        }

        Tile t = ScriptableObject.CreateInstance<Tile>();
        t.sprite = s;
        t.color = Color.white;
        t.colliderType = Tile.ColliderType.Grid;
        AssetDatabase.CreateAsset(t, path);
        return t;
    }
}