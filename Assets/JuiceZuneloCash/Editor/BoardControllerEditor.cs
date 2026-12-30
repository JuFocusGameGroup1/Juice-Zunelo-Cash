using JuiceZuneloCash.Core.GlassSim;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using UnityEditor;
using UnityEngine;

namespace JuiceZuneloCash.EditorTools
{
    [CustomEditor(typeof(BoardController))]
    public sealed class BoardControllerEditor : Editor
    {
        private bool _foldoutTierParams;
        private bool _tierScaleFoldout = true;
        private bool _editorPreview = true;
        private int _editTier = 1;
        private GameObject _previewGo;
        private SpriteRenderer _previewSr;

        private static readonly string[] TierOptionNames =
        {
            "1号杯 (T1)", "2号杯 (T2)", "3号杯 (T3)", "4号杯 (T4)",
            "5号杯 (T5)", "6号杯 (T6)", "7号杯 (T7)", "8号杯 (T8)",
            "9号杯 (T9)", "10号杯 (T10)", "11号杯 (T11)", "12号杯 (T12)",
            "13号杯 (T13)", "14号杯 (T14)", "15号杯 (T15)", "16号杯 (T16)"
        };

        private void OnEnable()
        {
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            DestroyPreviewObject();
        }

        private void OnDestroy()
        {
            EditorApplication.update -= OnEditorUpdate;
            DestroyPreviewObject();
        }

        private void OnEditorUpdate()
        {
            BoardController board = target as BoardController;
            bool keep = _editorPreview && board != null && Selection.activeObject == board;
            if (!keep) DestroyPreviewObject();
        }

        private void DestroyPreviewObject()
        {
            if (_previewGo != null)
            {
                DestroyImmediate(_previewGo);
            }
            _previewGo = null;
            _previewSr = null;
        }

        private static readonly int[] QuickParamTiers = { 1, 4, 10, 16, 17 };

        private static readonly string[] CornerPropPaths =
        {
            "_settings.TableFarLeft", "_settings.TableFarRight",
            "_settings.TableNearRight", "_settings.TableNearLeft"
        };

        private static readonly string[] CornerNames =
        {
            "远左 farLeft", "远右 farRight", "近右 nearRight", "近左 nearLeft"
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            bool changed = serializedObject.ApplyModifiedProperties();

            BoardController board = (BoardController)target;
            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("物理边界框（GlassSim 梯形）", EditorStyles.boldLabel);

            ReadCurrentQuad(out _, out Vector3[] worldPos, out GlassBoardMapping map);
            bool useCustom = serializedObject.FindProperty("_settings.UseCustomTableCorners").boolValue;
            EditorGUILayout.LabelField("当前模式", useCustom ? "自定义四角" : "默认物理边界（TableGeometry.CreateDefault）");

            if (!IsQuadValid(map, worldPos))
            {
                EditorGUILayout.HelpBox("四角交叉、凹多边形或顺序错误：请保持 远左 → 远右 → 近右 → 近左 顺序。", MessageType.Warning);
            }

            if (GUILayout.Button("重置为当前默认映射四角"))
            {
                GlassVec2 c0 = new GlassVec2(-6.24f, 8.50f);
                GlassVec2 c1 = new GlassVec2(6.36f, 8.42f);
                GlassVec2 c2 = new GlassVec2(9.22f, -10.57f);
                GlassVec2 c3 = new GlassVec2(-9.08f, -10.52f);
                SetDesignProp(CornerPropPaths[0], c0, map);
                SetDesignProp(CornerPropPaths[1], c1, map);
                SetDesignProp(CornerPropPaths[2], c2, map);
                SetDesignProp(CornerPropPaths[3], c3, map);
                serializedObject.FindProperty("_settings.UseCustomTableCorners").boolValue = false;
                ApplyAndRefresh(board);
                changed = false;
            }

            if (GUILayout.Button("开启并贴合美术托盘预设"))
            {
                serializedObject.FindProperty(CornerPropPaths[0]).vector2Value = new Vector2(84f, 329f);
                serializedObject.FindProperty(CornerPropPaths[1]).vector2Value = new Vector2(456f, 331f);
                serializedObject.FindProperty(CornerPropPaths[2]).vector2Value = new Vector2(495f, 890f);
                serializedObject.FindProperty(CornerPropPaths[3]).vector2Value = new Vector2(45f, 890f);
                serializedObject.FindProperty("_settings.UseCustomTableCorners").boolValue = true;
                ApplyAndRefresh(board);
                changed = false;
            }

            if (GUILayout.Button("关闭自定义（恢复默认物理边界）"))
            {
                serializedObject.FindProperty("_settings.UseCustomTableCorners").boolValue = false;
                ApplyAndRefresh(board);
                changed = false;
            }

            if (changed)
            {
                ApplyAndRefresh(board);
            }

            EditorGUILayout.HelpBox(
                "直接在 Scene 视图拖动四个角手柄即可调整物理边界（首次拖动会自动开启自定义，Ctrl/Cmd+Z 可撤销）。"
                + "拖拽只改变物理边界，不改变杯子大小或速度的映射 k/offset。"
                + "保存到 Prefab：在 Inspector 顶部点 Overrides → Apply All（或进入 Board.prefab 的 Prefab Mode 编辑保存）。",
                MessageType.Info);
            EditorGUILayout.HelpBox(
                "场景按档位预览：选中 Board 后 Scene 视图发射点上方 1.2 处显示当前选中档贴图与青色碰撞椭圆/品红融合参考椭圆。黄色中心点拖动调碰撞椭圆相对杯图的上移/左右偏移（Collision Lift/Offset），右端与上端手柄改该档宽高倍率。",
                MessageType.None);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6f);
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("杯子碰撞体可视化", EditorStyles.boldLabel);

            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_debugDrawCupColliders"),
                new GUIContent("碰撞参考圆 / 胶囊轮廓", "PairFootprint 下画贴墙判定圆（绿，RimRadius+EdgeRim）与 BodyRadius 参考圆（浅蓝）；Capsule 下画亮绿精确胶囊。"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_debugDrawFootprintMarkers"),
                new GUIContent("碰撞锚点十字与物理底边", "PairFootprint 下青色十字为 FootCenter、橙线为 body.BottomEdgeY；Capsule 下青色十字为胶囊中心、橙线为胶囊底边。"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_debugDrawContactEllipses"),
                new GUIContent("碰撞轮廓与融合圈", "PairFootprint 下黄色为两杯组合的中心轨迹椭圆（B 足印中心相对 A 的触发轨迹，不是单杯大小）与品红外扩椭圆；Capsule 下品红为 r+fuseGap 等距外扩胶囊。"));
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(board);
                SceneView.RepaintAll();
            }
            else
            {
                serializedObject.ApplyModifiedProperties();
            }

            EditorGUILayout.HelpBox(
                "运行时物理 Debug（Game 视图可见）：悬浮面板默认关闭，按 F2 或在下方点按钮打开；F3 直接切物理轮廓线框、F4 切接触显示，不依赖悬浮面板是否显示。"
                + "青色椭圆 = 单杯碰撞轮廓（两椭圆相切即碰撞）；FuseGap 品红轮廓 = 融合参考范围。",
                MessageType.None);
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("在 Game 视图切换物理 Debug (F3)"))
                {
                    var dbg = board.PhysicsDebug;
                    dbg.ShowShapes = !dbg.ShowShapes;
                }
                if (GUILayout.Button(board.PhysicsDebug.ShowFloatingPanel ? "隐藏物理 Debug 悬浮面板 (F2)" : "显示物理 Debug 悬浮面板 (F2)"))
                {
                    board.PhysicsDebug.ShowFloatingPanel = !board.PhysicsDebug.ShowFloatingPanel;
                }
            }

            EditorGUILayout.Space(4f);
            EnsureTierScalesArraySize();
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.LabelField("Editor 场景可视化编辑（不进 Play 直接调档）", EditorStyles.boldLabel);
            _editorPreview = EditorGUILayout.ToggleLeft("在 Scene 视图显示档位预览与手柄", _editorPreview);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("<", GUILayout.Width(24)))
            {
                _editTier = _editTier <= 1 ? 16 : _editTier - 1;
            }
            _editTier = EditorGUILayout.Popup(_editTier - 1, TierOptionNames, GUILayout.MinWidth(110)) + 1;
            if (GUILayout.Button(">", GUILayout.Width(24)))
            {
                _editTier = _editTier >= 16 ? 1 : _editTier + 1;
            }
            EditorGUILayout.EndHorizontal();

            SerializedProperty tierArr = serializedObject.FindProperty("_settings.TierEllipseScales");
            if (tierArr != null && tierArr.arraySize >= _editTier)
            {
                SerializedProperty curEl = tierArr.GetArrayElementAtIndex(_editTier - 1);
                if (curEl != null)
                {
                    SerializedProperty curW = curEl.FindPropertyRelative("width");
                    SerializedProperty curH = curEl.FindPropertyRelative("height");
                    if (curW != null && curH != null)
                    {
                        curW.floatValue = EditorGUILayout.Slider("当前档 W", curW.floatValue, 0.2f, 2f);
                        curH.floatValue = EditorGUILayout.Slider("当前档 H", curH.floatValue, 0.2f, 2f);
                    }
                }
            }
            SerializedProperty liftPropUi = serializedObject.FindProperty("_settings.CollisionLiftPixels");
            SerializedProperty offXPropUi = serializedObject.FindProperty("_settings.CollisionOffsetXPixels");
            if (liftPropUi != null) liftPropUi.floatValue = EditorGUILayout.Slider("碰撞上移 (px)", liftPropUi.floatValue, -30f, 80f);
            if (offXPropUi != null) offXPropUi.floatValue = EditorGUILayout.Slider("碰撞水平偏移 (px)", offXPropUi.floatValue, -40f, 40f);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.HelpBox(
                "无需进入 Play：在 Scene 视图选中 Board，黄色中心点上下/左右拖动调碰撞椭圆相对杯图的位置；右/上两端圆点调宽高大小。取消选中自动隐藏预览。",
                MessageType.Info);

            EditorGUILayout.Space(4f);
            serializedObject.Update();
            _tierScaleFoldout = EditorGUILayout.Foldout(_tierScaleFoldout, "按档位椭圆倍率（T1~T16）", true);
            if (_tierScaleFoldout)
            {
                EditorGUILayout.LabelField("配对椭圆缩放 = 两档倍率均值 × 全局缩放（上方 Ellipse Scale 为全局乘数）。", EditorStyles.miniLabel);
                SerializedProperty arrProp = serializedObject.FindProperty("_settings.TierEllipseScales");
                if (arrProp != null && arrProp.isArray)
                {
                    if (GUILayout.Button("全部重置为 1"))
                    {
                        for (int i = 0; i < arrProp.arraySize; i++)
                        {
                            SerializedProperty el = arrProp.GetArrayElementAtIndex(i);
                            if (el == null) continue;
                            SerializedProperty wp = el.FindPropertyRelative("width");
                            SerializedProperty hp = el.FindPropertyRelative("height");
                            if (wp != null) wp.floatValue = 1f;
                            if (hp != null) hp.floatValue = 1f;
                        }
                        serializedObject.ApplyModifiedProperties();
                        SceneView.RepaintAll();
                    }

                    int count = Mathf.Min(16, arrProp.arraySize);
                    for (int i = 0; i < count; i++)
                    {
                        SerializedProperty el = arrProp.GetArrayElementAtIndex(i);
                        if (el == null) continue;
                        SerializedProperty wp = el.FindPropertyRelative("width");
                        SerializedProperty hp = el.FindPropertyRelative("height");
                        if (wp == null || hp == null) continue;

                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.LabelField("T" + (i + 1), GUILayout.Width(26));
                        EditorGUILayout.LabelField("W", GUILayout.Width(12));
                        float wVal = EditorGUILayout.Slider(wp.floatValue, 0.3f, 2f, GUILayout.MinWidth(60));
                        EditorGUILayout.LabelField("H", GUILayout.Width(12));
                        float hVal = EditorGUILayout.Slider(hp.floatValue, 0.3f, 2f, GUILayout.MinWidth(60));
                        EditorGUILayout.EndHorizontal();

                        wp.floatValue = Mathf.Clamp(wVal, 0.2f, 2f);
                        hp.floatValue = Mathf.Clamp(hVal, 0.2f, 2f);
                    }
                }
            }
            serializedObject.ApplyModifiedProperties();

            bool useCapsule = serializedObject.FindProperty("_settings.UseCapsuleCollision").boolValue;
            string foldoutTitle = useCapsule
                ? "档位胶囊参数速查（Capsule 模式：FitCapsuleToSprite 相对杯根局部 Unity 单位，Growth=1）"
                : "档位足印参数速查（PairFootprint 模式：物理值与乘 k 后的 Unity 值，Growth=1）";
            _foldoutTierParams = EditorGUILayout.Foldout(_foldoutTierParams, foldoutTitle);
            if (_foldoutTierParams)
            {
                if (!useCapsule)
                {
                    float k = board.GetBaselineMapping().UnityPerPhysics;
                    for (int i = 0; i < QuickParamTiers.Length; i++)
                    {
                        int tier = QuickParamTiers[i];
                        GlassBody b = GlassBody.Create(0, tier, default(GlassVec2), default(GlassVec2), 1f);
                        string label = tier == 17 ? "炸弹(17)" : "T" + tier;
                        EditorGUILayout.LabelField(string.Format(
                            "{0}：物理 BodyRadius={1:F3} PackDepth={2:F3} FootShift=({3:F3}, {4:F3})",
                            label, b.BodyRadius, b.PackDepth, b.FootShift.X, b.FootShift.Y), EditorStyles.miniLabel);
                        EditorGUILayout.LabelField(string.Format(
                            "    乘 k({0:F3}) 后 Unity：BodyR={1:F3} PackD={2:F3} FootShift=({3:F3}, {4:F3})",
                            k, b.BodyRadius * k, b.PackDepth * k, b.FootShift.X * k, b.FootShift.Y * k), EditorStyles.miniLabel);
                    }
                    EditorGUILayout.LabelField("注：足印椭圆由 PairShape.Compute 按两杯 PackDepth 与 pairContact 表加权计算（见黄碰撞椭圆）。",
                        EditorStyles.miniLabel);
                }
                else
                {
                    float scaleMul = Mathf.Max(0.01f, board.Settings.CapsuleColliderScale);
                    for (int i = 0; i < QuickParamTiers.Length; i++)
                    {
                        int tier = QuickParamTiers[i];
                        ComputeTierCapsuleLocal(board, tier, out Vector2 size, out Vector2 centerLocal);
                        string label = tier == 17 ? "炸弹(17)" : "T" + tier;
                        Vector2 scaledSize = size * scaleMul;
                        Vector2 scaledCenter = centerLocal * scaleMul;
                        EditorGUILayout.LabelField(string.Format("{0}：原 size=({1:F3}, {2:F3}) centerLocal=({3:F3}, {4:F3})",
                            label, size.x, size.y, centerLocal.x, centerLocal.y), EditorStyles.miniLabel);
                        EditorGUILayout.LabelField(string.Format("    ×CapsuleColliderScale({0:F2}) 后：size=({1:F3}, {2:F3}) center=({3:F3}, {4:F3})",
                            scaleMul, scaledSize.x, scaledSize.y, scaledCenter.x, scaledCenter.y), EditorStyles.miniLabel);
                    }
                    EditorGUILayout.LabelField("注：size 为 CapsuleCollider2D.size，centerLocal = collider.localPosition + capsule.offset（均相对杯根）。",
                        EditorStyles.miniLabel);
                }
            }

            EditorGUILayout.HelpBox(
                useCapsule
                    ? "当前模式：Capsule（UseCapsuleCollision 开启，与 Cup.prefab 一致的胶囊碰撞）。融合间隙由 CapsuleFuseGap 经 FuseGapOverride 控制。"
                    + "Gizmos：亮绿=真实胶囊轮廓，品红=按 EffectiveFuseGap 等距外扩的融合圈（需开碰撞参考圆），青十字=胶囊中心，橙线=胶囊底边（GetBottomEdgeY），灰线=根锚点 Position。"
                    : "当前模式：PairFootprint（UseCapsuleCollision 关闭，Juice 原版椭圆足印碰撞，推荐默认）。融合间隙恢复内核原生 GlassTuning.Fusion.FuseGap = 0.1（物理单位），不受 CapsuleFuseGap 覆盖。"
                    + "Gizmos：绿圈=贴墙判定圆（RimRadius+EdgeRim）、浅蓝圈=BodyRadius、青十字=FootCenter、橙线=物理底边 BottomEdgeY；"
                    + "开启“碰撞轮廓与融合圈”后，邻近杯对另画黄色真实 PairShape 碰撞椭圆与品红融合间隙外扩椭圆。Play 下切换 UseCapsuleCollision 立即生效。",
                MessageType.Info);
            EditorGUILayout.EndVertical();
        }

        private static void ComputeTierCapsuleLocal(BoardController board, int tier, out Vector2 size, out Vector2 centerLocal)
        {
            if (tier == 17)
            {
                float bombDiameter = Mathf.Max(0.01f, board.Settings.BombRadius) * 2f;
                size = new Vector2(bombDiameter, bombDiameter);
                centerLocal = Vector2.zero;
                return;
            }

            CapsuleCollider2D cap = board.CupPrefab != null ? board.CupPrefab.Capsule : null;
            Vector2 refSize = cap != null ? cap.size : new Vector2(0.36f, 0.22f);
            Vector2 refOffset = cap != null ? cap.offset : new Vector2(0f, 0.04f);
            Vector3 refPos = cap != null ? cap.transform.localPosition : new Vector3(0f, 0.075f, 0f);
            float refBottomY = refPos.y + refOffset.y - refSize.y * 0.5f;

            float scaleX = 1f, scaleY = 1f;
            if (tier != 17 && board.CupPrefab != null && board.CupPrefab.Renderer != null && board.CupPrefab.Renderer.sprite != null)
            {
                GameArt art = typeof(BoardController)
                    .GetField("_art", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.GetValue(board) as GameArt;
                if (art != null)
                {
                    Vector2 refSpriteSize = GameArt.DesignSize(board.CupPrefab.Renderer.sprite);
                    Vector2 tierSpriteSize = GameArt.DesignSize(art.Cup(tier));
                    if (refSpriteSize.x > 0.01f && refSpriteSize.y > 0.01f && tierSpriteSize.x > 0.01f && tierSpriteSize.y > 0.01f)
                    {
                        scaleX = tierSpriteSize.x / refSpriteSize.x;
                        scaleY = tierSpriteSize.y / refSpriteSize.y;
                    }
                }
            }

            size = new Vector2(refSize.x * scaleX, refSize.y * scaleY);
            Vector2 offset = new Vector2(refOffset.x * scaleX, refOffset.y * scaleY);
            float posX = refPos.x * scaleX;
            float posY = refBottomY + size.y * 0.5f - offset.y;
            centerLocal = new Vector2(posX + offset.x, posY + offset.y);
        }

        private void SetDesignProp(string path, GlassVec2 physCorner, GlassBoardMapping map)
        {
            GlassVec2 u = map.ToUnity(physCorner);
            GlassVec2 d = GlassBoardMapping.UnityToDesignPx(u, BoardSettings.PixelsPerUnit, GameArt.DesignHeight);
            serializedObject.FindProperty(path).vector2Value = new Vector2(d.X, d.Y);
        }

        private void ApplyAndRefresh(BoardController board)
        {
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(board);
            board.ApplyTableGeometryFromSettings();
            SceneView.RepaintAll();
        }

        private void ReadCurrentQuad(out Vector2[] designPx, out Vector3[] worldPos, out GlassBoardMapping map)
        {
            BoardController board = (BoardController)target;
            map = board.GetBaselineMapping();
            float ppu = BoardSettings.PixelsPerUnit;
            float dh = GameArt.DesignHeight;
            float planeZ = board.transform.position.z;
            bool custom = serializedObject.FindProperty("_settings.UseCustomTableCorners").boolValue;

            designPx = new Vector2[4];
            worldPos = new Vector3[4];

            if (custom)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector2 d = serializedObject.FindProperty(CornerPropPaths[i]).vector2Value;
                    designPx[i] = d;
                    GlassVec2 u = GlassBoardMapping.DesignPxToUnity(new GlassVec2(d.x, d.y), ppu, dh);
                    worldPos[i] = new Vector3(u.X, u.Y, planeZ);
                }
            }
            else
            {
                var baseTable = TableGeometry.CreateDefault();
                for (int i = 0; i < 4; i++)
                {
                    GlassVec2 u = map.ToUnity(baseTable.Corners[i]);
                    worldPos[i] = new Vector3(u.X, u.Y, planeZ);
                    GlassVec2 d = GlassBoardMapping.UnityToDesignPx(u, ppu, dh);
                    designPx[i] = new Vector2(d.X, d.Y);
                }
            }
        }

        private static bool IsQuadValid(GlassBoardMapping map, Vector3[] worldPos)
        {
            TableGeometry t = map.BuildTableFromUnityCorners(
                new GlassVec2(worldPos[0].x, worldPos[0].y),
                new GlassVec2(worldPos[1].x, worldPos[1].y),
                new GlassVec2(worldPos[2].x, worldPos[2].y),
                new GlassVec2(worldPos[3].x, worldPos[3].y));
            return GlassBoardMapping.IsTableQuadValid(t);
        }

        public void OnSceneGUI()
        {
            BoardController board = (BoardController)target;
            serializedObject.Update();

            ReadCurrentQuad(out Vector2[] designPx, out Vector3[] positions, out GlassBoardMapping map);
            float planeZ = board.transform.position.z;
            bool custom = serializedObject.FindProperty("_settings.UseCustomTableCorners").boolValue;
            bool valid = IsQuadValid(map, positions);

            Color prevColor = Handles.color;
            Color lineColor = valid ? Color.green : Color.red;
            Handles.color = lineColor;

            for (int e = 0; e < 4; e++)
            {
                Vector3 a = positions[e];
                Vector3 b = positions[(e + 1) % 4];
                Handles.DrawLine(a, b);

                Vector3 dir = b - a;
                if (dir.sqrMagnitude > 1e-8f)
                {
                    dir.Normalize();
                    Vector3 inward = new Vector3(dir.y, -dir.x, 0f);
                    Vector3 mid = (a + b) * 0.5f;
                    Vector3 tip = mid + inward * 0.35f;
                    Vector3 perp = new Vector3(-inward.y, inward.x, 0f);
                    Handles.color = Color.cyan;
                    Handles.DrawLine(mid, tip);
                    Handles.DrawLine(tip, tip - inward * 0.1f + perp * 0.07f);
                    Handles.DrawLine(tip, tip - inward * 0.1f - perp * 0.07f);
                    Handles.color = lineColor;
                }
            }

            for (int i = 0; i < 4; i++)
            {
                Handles.Label(
                    positions[i] + new Vector3(0.1f, 0.15f, 0f),
                    string.Format("{0} ({1:F1}, {2:F1})", CornerNames[i], designPx[i].x, designPx[i].y));
            }

            if (!valid)
            {
                Vector3 centroid = (positions[0] + positions[1] + positions[2] + positions[3]) * 0.25f;
                Handles.Label(centroid, "四角交叉或顺序错误，物理边界可能异常");
            }

            for (int i = 0; i < 4; i++)
            {
                Vector3 currentPos = new Vector3(positions[i].x, positions[i].y, planeZ);
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.FreeMoveHandle(
                    currentPos, HandleUtility.GetHandleSize(currentPos) * 0.18f, Vector3.zero, Handles.SphereHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    Vector3 clamped = new Vector3(moved.x, moved.y, planeZ);
                    Vector2 movedDesign = new Vector2(
                        clamped.x * BoardSettings.PixelsPerUnit,
                        GameArt.DesignHeight - clamped.y * BoardSettings.PixelsPerUnit);

                    if (!custom)
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            serializedObject.FindProperty(CornerPropPaths[k]).vector2Value = designPx[k];
                        }
                        serializedObject.FindProperty("_settings.UseCustomTableCorners").boolValue = true;
                        custom = true;
                    }

                    serializedObject.FindProperty(CornerPropPaths[i]).vector2Value = movedDesign;
                    serializedObject.ApplyModifiedProperties();
                    EditorUtility.SetDirty(board);
                    board.ApplyTableGeometryFromSettings();

                    positions[i] = clamped;
                    SceneView.RepaintAll();
                }
            }

            DrawEllipseTierPreviewAndHandles(board, map, planeZ);

            Handles.color = prevColor;
        }

        private void EnsureTierScalesArraySize()
        {
            serializedObject.Update();
            SerializedProperty arrProp = serializedObject.FindProperty("_settings.TierEllipseScales");
            if (arrProp == null || !arrProp.isArray) return;
            bool changed = false;
            if (arrProp.arraySize != 16)
            {
                arrProp.arraySize = 16;
                changed = true;
            }
            for (int i = 0; i < 16; i++)
            {
                SerializedProperty el = arrProp.GetArrayElementAtIndex(i);
                if (el == null) continue;
                SerializedProperty wp = el.FindPropertyRelative("width");
                SerializedProperty hp = el.FindPropertyRelative("height");
                if (wp != null && wp.floatValue <= 0f) { wp.floatValue = 1f; changed = true; }
                if (hp != null && hp.floatValue <= 0f) { hp.floatValue = 1f; changed = true; }
            }
            if (changed) serializedObject.ApplyModifiedProperties();
        }

        private void EnsurePreviewObject(Sprite sprite, Vector3 rootPos, float cupScale)
        {
            if (_previewGo == null || _previewSr == null)
            {
                DestroyPreviewObject();
                _previewGo = new GameObject("GlassEllipseEditPreview");
                _previewGo.hideFlags = HideFlags.HideAndDontSave;
                _previewGo.transform.localScale = Vector3.one;

                var visualGo = new GameObject("Visual");
                visualGo.transform.SetParent(_previewGo.transform, false);
                _previewSr = visualGo.AddComponent<SpriteRenderer>();
                _previewSr.sortingOrder = 2500;
            }

            _previewGo.transform.position = rootPos;
            _previewGo.transform.rotation = Quaternion.identity;
            _previewGo.transform.localScale = Vector3.one;

            _previewSr.sprite = sprite;
            _previewSr.sortingOrder = 2500;
            Transform vt = _previewSr.transform;
            vt.localScale = new Vector3(cupScale, cupScale, 1f);
            if (sprite != null)
            {
                float bottomOffset = -sprite.bounds.min.y;
                vt.localPosition = new Vector3(0f, bottomOffset * cupScale, 0f);
            }
            else
            {
                vt.localPosition = Vector3.zero;
            }
        }

        private static GameArt ResolveArtForPreview(SerializedObject so)
        {
            SerializedProperty artProp = so.FindProperty("_art");
            if (artProp != null && artProp.objectReferenceValue is GameArt art) return art;
            string[] guids = AssetDatabase.FindAssets("t:GameArt");
            if (guids != null && guids.Length > 0)
            {
                return AssetDatabase.LoadAssetAtPath<GameArt>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            return null;
        }

        private static void DrawEllipseLoopHandles(Vector3 center, float ux, float uy, Color color)
        {
            Handles.color = color;
            Vector3 prev = center + new Vector3(ux, 0f, 0f);
            for (int s = 1; s <= 32; s++)
            {
                float theta = (s * Mathf.PI * 2f) / 32f;
                Vector3 cur = center + new Vector3(ux * Mathf.Cos(theta), uy * Mathf.Sin(theta), 0f);
                Handles.DrawLine(prev, cur);
                prev = cur;
            }
        }

        private void DrawEllipseTierPreviewAndHandles(BoardController board, GlassBoardMapping map, float planeZ)
        {
            if (!_editorPreview || board == null)
            {
                DestroyPreviewObject();
                return;
            }

            SerializedProperty useCapsuleProp = serializedObject.FindProperty("_settings.UseCapsuleCollision");
            if (useCapsuleProp != null && useCapsuleProp.boolValue)
            {
                DestroyPreviewObject();
                Handles.Label(
                    new Vector3(board.ShooterPosition.x, board.ShooterPosition.y + 1.2f, planeZ),
                    "Capsule 模式下该预览隐藏，请关闭 Use Capsule Collision");
                return;
            }

            EnsureTierScalesArraySize();
            serializedObject.Update();
            SerializedProperty arrProp = serializedObject.FindProperty("_settings.TierEllipseScales");
            if (arrProp == null || arrProp.arraySize < _editTier) return;
            SerializedProperty el = arrProp.GetArrayElementAtIndex(_editTier - 1);
            SerializedProperty wProp = el != null ? el.FindPropertyRelative("width") : null;
            SerializedProperty hProp = el != null ? el.FindPropertyRelative("height") : null;
            if (wProp == null || hProp == null) return;

            SerializedProperty gwProp = serializedObject.FindProperty("_settings.EllipseWidthScale");
            SerializedProperty ghProp = serializedObject.FindProperty("_settings.EllipseHeightScale");
            float globalW = gwProp != null ? Mathf.Max(0.01f, gwProp.floatValue) : 1f;
            float globalH = ghProp != null ? Mathf.Max(0.01f, ghProp.floatValue) : 1f;
            float tierW = wProp.floatValue;
            float tierH = hProp.floatValue;
            float ws = globalW * tierW;
            float hs = globalH * tierH;

            Vector3 p = new Vector3(board.ShooterPosition.x, board.ShooterPosition.y + 1.2f, planeZ);
            float cupScale = board.Settings != null ? Mathf.Max(0.05f, board.Settings.CupScale) : 1f;
            GameArt art = ResolveArtForPreview(serializedObject);
            Sprite sprite = art != null ? art.Cup(_editTier) : null;
            EnsurePreviewObject(sprite, p, cupScale);

            float k = map.UnityPerPhysics;
            GlassBody sample = GlassBody.Create(1, _editTier, default(GlassVec2), default(GlassVec2), 1f);
            PairFootprint baseFp = PairShape.Compute(in sample, in sample, 1f, 1f);
            PairFootprint scaledFp = PairShape.Compute(in sample, in sample, ws, hs);

            float baseHalfA0 = (baseFp.HalfLength + baseFp.Radius) * 0.5f;
            float baseHalfB0 = baseFp.Radius * 0.5f;
            float ux = (scaledFp.HalfLength + scaledFp.Radius) * 0.5f * k;
            float uy = scaledFp.Radius * 0.5f * k;

            Vector3 spriteRootP = _previewGo != null ? _previewGo.transform.position : p;
            SerializedProperty liftPxProp = serializedObject.FindProperty("_settings.CollisionLiftPixels");
            SerializedProperty offXProp = serializedObject.FindProperty("_settings.CollisionOffsetXPixels");
            float liftPx = liftPxProp != null ? liftPxProp.floatValue : 14f;
            float offXPx = offXProp != null ? offXProp.floatValue : 0f;
            Vector3 cEllipse = spriteRootP + new Vector3(offXPx / BoardSettings.PixelsPerUnit, liftPx / BoardSettings.PixelsPerUnit, 0f);

            DrawEllipseLoopHandles(cEllipse, ux, uy, new Color(0.1f, 0.95f, 1f, 1f));
            float fuseHalfK = GlassTuning.Fusion.FuseGap * 0.5f * k;
            DrawEllipseLoopHandles(cEllipse, ux + fuseHalfK, uy + fuseHalfK, new Color(1f, 0.3f, 0.8f, 0.85f));

            const float arm = 0.06f;
            Handles.color = new Color(0.2f, 0.85f, 1f, 1f);
            Handles.DrawLine(new Vector3(cEllipse.x - arm, cEllipse.y, cEllipse.z), new Vector3(cEllipse.x + arm, cEllipse.y, cEllipse.z));
            Handles.DrawLine(new Vector3(cEllipse.x, cEllipse.y - arm, cEllipse.z), new Vector3(cEllipse.x, cEllipse.y + arm, cEllipse.z));

            Handles.Label(
                new Vector3(cEllipse.x - ux, cEllipse.y + Mathf.Max(uy, 0.3f) + 0.2f, cEllipse.z),
                string.Format("Edit T{0} W:{1:0.00} H:{2:0.00} Lift:{3:0}px", _editTier, tierW, tierH, liftPx));

            Vector3 rightPos = cEllipse + new Vector3(ux, 0f, 0f);
            EditorGUI.BeginChangeCheck();
            Vector3 movedRight = Handles.FreeMoveHandle(
                rightPos, HandleUtility.GetHandleSize(rightPos) * 0.13f, Vector3.zero, Handles.CircleHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                float newUx = Mathf.Max(0.02f, Mathf.Abs(movedRight.x - cEllipse.x));
                float newW = Mathf.Clamp((newUx / Mathf.Max(1e-5f, baseHalfA0 * k)) / globalW, 0.2f, 2f);
                wProp.floatValue = newW;
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(board);
                SceneView.RepaintAll();
            }

            Vector3 topPos = cEllipse + new Vector3(0f, uy, 0f);
            EditorGUI.BeginChangeCheck();
            Vector3 movedTop = Handles.FreeMoveHandle(
                topPos, HandleUtility.GetHandleSize(topPos) * 0.13f, Vector3.zero, Handles.CircleHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                float newUy = Mathf.Max(0.02f, Mathf.Abs(movedTop.y - cEllipse.y));
                float newH = Mathf.Clamp((newUy / Mathf.Max(1e-5f, baseHalfB0 * k)) / globalH, 0.2f, 2f);
                hProp.floatValue = newH;
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(board);
                SceneView.RepaintAll();
            }

            Handles.color = Color.yellow;
            EditorGUI.BeginChangeCheck();
            Vector3 movedCenter = Handles.FreeMoveHandle(
                cEllipse, HandleUtility.GetHandleSize(cEllipse) * 0.16f, Vector3.zero, Handles.CircleHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                float newLiftPx = Mathf.Clamp((movedCenter.y - p.y) * BoardSettings.PixelsPerUnit, -30f, 80f);
                float newOffsetXPx = Mathf.Clamp((movedCenter.x - p.x) * BoardSettings.PixelsPerUnit, -40f, 40f);
                if (liftPxProp != null) liftPxProp.floatValue = newLiftPx;
                if (offXProp != null) offXProp.floatValue = newOffsetXPx;
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(board);
                SceneView.RepaintAll();
            }
        }
    }
}
