using System.Collections.Generic;
using EditSystem.FurnitureEditMode;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    // Shows every furniture of a registry with its sprite drawn over its footprint,
    // to check that the sprite size matches the cells it takes.
    public class FurnitureGalleryWindow : EditorWindow
    {
        [SerializeField] private FurnitureRegistryScrObj registry;

        // In world units: half the Tilemap cell size
        [SerializeField] private float hexWorldRadius = 0.5f;

        private const float CardWidth = 210f;
        private const float CardSpacing = 10f;
        private const float CombinedPanelHeight = 200f;
        private const float HexSize = 15f; // radius in pixels

        private const float SpriteAlpha = 0.85f;
        private const float HexWorldRadiusMin = 0.1f;
        private const float HexWorldRadiusMax = 5f;

        private SerializedObject _serializedSelf;
        private SerializedProperty _registryProp;
        private SerializedProperty _hexWorldRadiusProp;
        private Vector2 _scroll;

        private GUIStyle _cardStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private bool _stylesInitialized;

        [MenuItem("Hivemind/Furniture Gallery")]
        public static void Open()
        {
            var window = GetWindow<FurnitureGalleryWindow>("Furniture Gallery");
            window.minSize = new Vector2(480f, 400f);
            window.Show();
        }

        private void OnEnable()
        {
            _serializedSelf = new SerializedObject(this);
            _registryProp = _serializedSelf.FindProperty("registry");
            _hexWorldRadiusProp = _serializedSelf.FindProperty("hexWorldRadius");
        }

        private void OnGUI()
        {
            EnsureStyles();
            _serializedSelf.Update();

            EditorGUILayout.Space(8f);
            EditorGUILayout.PropertyField(_registryProp, new GUIContent("Furniture Registry"));
            EditorGUILayout.Space(4f);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                new GUIContent("Hex Radius (u)",
                    "Radius of a hex cell in world units (0.5 for a 1x1 Tilemap cell). Sets the sprite scale."),
                GUILayout.Width(100f));
            _hexWorldRadiusProp.floatValue = GUILayout.HorizontalSlider(
                _hexWorldRadiusProp.floatValue, HexWorldRadiusMin, HexWorldRadiusMax);
            EditorGUILayout.LabelField(
                $"{_hexWorldRadiusProp.floatValue:F2} u",
                GUILayout.Width(40f));
            EditorGUILayout.EndHorizontal();

            _serializedSelf.ApplyModifiedProperties();

            EditorGUILayout.Space(4f);

            if (registry == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign a FurnitureRegistryScrObj asset to browse its contents.",
                    MessageType.Info);
                return;
            }

            List<FurnitureDefinitionScrObj> all = registry.furnitures;

            if (all == null || all.Count == 0)
            {
                EditorGUILayout.HelpBox("The registry contains no furniture.", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField(
                $"{all.Count} furniture definition{(all.Count == 1 ? "" : "s")}",
                EditorStyles.centeredGreyMiniLabel);

            EditorGUILayout.Space(6f);

            int columns = Mathf.Max(1, Mathf.FloorToInt(
                (position.width - CardSpacing) / (CardWidth + CardSpacing)));

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            int index = 0;
            while (index < all.Count)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(CardSpacing);

                for (int col = 0; col < columns && index < all.Count; col++, index++)
                {
                    DrawCard(all[index]);
                    GUILayout.Space(CardSpacing);
                }

                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
                GUILayout.Space(CardSpacing);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawCard(FurnitureDefinitionScrObj def)
        {
            using var _ = new EditorGUILayout.VerticalScope(
                _cardStyle, GUILayout.Width(CardWidth), GUILayout.ExpandHeight(false));

            EditorGUILayout.LabelField(
                string.IsNullOrEmpty(def.furnitureName) ? "(unnamed)" : def.furnitureName,
                _titleStyle);
            EditorGUILayout.LabelField(def.id, _subtitleStyle);

            GUILayout.Space(4f);

            EditorGUILayout.BeginHorizontal();
            DrawTag("Rotate", def.canRotate);
            GUILayout.Space(4f);
            DrawTag("Mirror", def.canMirror);
            EditorGUILayout.EndHorizontal();

            int extraCells = def.footprint?.Count ?? 0;
            EditorGUILayout.LabelField(
                $"Footprint: {extraCells + 1} cell{(extraCells + 1 == 1 ? "" : "s")} (pivot + {extraCells})",
                _subtitleStyle);

            GUILayout.Space(4f);

            Rect panelRect = GUILayoutUtility.GetRect(
                CardWidth, CombinedPanelHeight,
                GUILayout.ExpandWidth(false));

            DrawCombinedPanel(panelRect, def);
        }

        private void DrawCombinedPanel(Rect rect, FurnitureDefinitionScrObj def)
        {
            EditorGUI.DrawRect(rect, new Color(0.13f, 0.13f, 0.13f));

            if (Event.current.type != EventType.Repaint) return;

            // The footprint doesn't include the pivot cell
            var cells = new List<Vector2Int> { Vector2Int.zero };
            if (def.footprint != null)
                cells.AddRange(def.footprint);

            Vector2 centroid = Vector2.zero;
            foreach (var cell in cells)
                centroid += AxialToPixel(cell, HexSize);
            centroid /= cells.Count;

            Vector2 origin = rect.center;

            Handles.BeginGUI();

            foreach (var cell in cells)
            {
                Vector2 pixelPos = origin + AxialToPixel(cell, HexSize) - centroid;
                bool isPivot = cell == Vector2Int.zero;

                Color fill = isPivot ? new Color(1f, 0.75f, 0.15f, 0.85f) : new Color(0.35f, 0.7f, 1f, 0.7f);
                Color outline = isPivot ? new Color(0.8f, 0.5f, 0f) : new Color(0.1f, 0.4f, 0.8f);

                DrawHex(pixelPos, HexSize, fill, outline);

                string label = isPivot ? "⬡" : $"{cell.x},{cell.y}";
                var labelStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 8,
                    normal = { textColor = isPivot ? Color.black : new Color(0.9f, 0.9f, 0.9f) }
                };
                float lw = HexSize * 2f, lh = HexSize * 1.2f;
                GUI.Label(
                    new Rect(pixelPos.x - lw * 0.5f, pixelPos.y - lh * 0.5f, lw, lh),
                    label, labelStyle);
            }

            Handles.EndGUI();

            if (def.sprite != null)
            {
                Vector2 pivotScreen = origin - centroid;

                // Ignores any scale set on the prefab
                float worldW = def.sprite.rect.width / def.sprite.pixelsPerUnit;
                float worldH = def.sprite.rect.height / def.sprite.pixelsPerUnit;

                float pixelsPerWorldUnit = HexSize / Mathf.Max(hexWorldRadius, 0.001f);
                float dispW = worldW * pixelsPerWorldUnit;
                float dispH = worldH * pixelsPerWorldUnit;

                // sprite.pivot is in pixels from the bottom left
                Vector2 normalizedPivot = new Vector2(
                    def.sprite.pivot.x / def.sprite.rect.width,
                    def.sprite.pivot.y / def.sprite.rect.height);

                // GUI y goes down, sprite y goes up
                var spriteRect = new Rect(
                    pivotScreen.x - normalizedPivot.x * dispW,
                    pivotScreen.y - (1f - normalizedPivot.y) * dispH,
                    dispW, dispH);

                // The sprite can be part of a sheet, so only draw its piece of the texture
                Texture2D tex = def.sprite.texture;
                Rect uv = def.sprite.textureRect;
                var texCoords = new Rect(
                    uv.x / tex.width,
                    uv.y / tex.height,
                    uv.width / tex.width,
                    uv.height / tex.height);

                var prevColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, SpriteAlpha);
                GUI.DrawTextureWithTexCoords(spriteRect, tex, texCoords, alphaBlend: true);
                GUI.color = prevColor;
            }

            DrawFootprintLegend(rect, def.sprite != null);
        }

        private static void DrawFootprintLegend(Rect containerRect, bool hasSprite)
        {
            const float swatchSize = 8f;
            const float legendH = 14f;
            float legendY = containerRect.yMax - legendH - 4f;
            float x = containerRect.x + 6f;

            void Swatch(Color color, string text)
            {
                EditorGUI.DrawRect(new Rect(x, legendY + 3f, swatchSize, swatchSize), color);
                x += swatchSize + 3f;
                GUI.Label(new Rect(x, legendY, 55f, legendH), text, EditorStyles.miniLabel);
                x += 58f;
            }

            Swatch(new Color(1f, 0.75f, 0.15f), "pivot");
            Swatch(new Color(0.35f, 0.7f, 1f), "footprint");
            if (hasSprite) Swatch(new Color(0.55f, 0.55f, 0.55f), "sprite");
        }

        // Flat-top hexes, y is negated because GUI y goes down
        private static Vector2 AxialToPixel(Vector2Int axial, float size)
        {
            float x = size * 1.5f * axial.x;
            float y = -size * (Mathf.Sqrt(3f) * 0.5f * axial.x + Mathf.Sqrt(3f) * axial.y);
            return new Vector2(x, y);
        }

        // Call between Handles.BeginGUI and EndGUI
        private static void DrawHex(Vector2 center, float size, Color fill, Color outline)
        {
            var verts = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float rad = Mathf.Deg2Rad * (60f * i);
                verts[i] = new Vector3(
                    center.x + size * Mathf.Cos(rad),
                    center.y + size * Mathf.Sin(rad));
            }

            Handles.color = fill;
            Handles.DrawAAConvexPolygon(verts);

            Handles.color = outline;
            for (int i = 0; i < 6; i++)
                Handles.DrawAAPolyLine(1.5f, verts[i], verts[(i + 1) % 6]);
        }

        private static void DrawTag(string label, bool enabled)
        {
            Color bg = enabled ? new Color(0.20f, 0.55f, 0.20f) : new Color(0.35f, 0.35f, 0.35f);
            var style = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            Rect r = GUILayoutUtility.GetRect(
                new GUIContent(label), style,
                GUILayout.Width(48f), GUILayout.Height(16f));
            EditorGUI.DrawRect(r, bg);
            GUI.Label(r, label, style);
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized) return;

            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(8, 8, 8, 8)
            };
            _titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _subtitleStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = new Color(0.6f, 0.6f, 0.6f) }
            };

            _stylesInitialized = true;
        }
    }
}