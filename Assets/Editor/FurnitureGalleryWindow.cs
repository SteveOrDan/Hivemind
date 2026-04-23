using System.Collections.Generic;
using EditSystem.FurnitureEditMode;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    /// <summary>
    /// Editor window that displays all furniture in a FurnitureRegistryScrObj.
    /// Each card shows the sprite overlaid on top of the hex footprint so you
    /// can judge the sprite's visual size relative to the cells it occupies.
    ///
    /// Open via:  Hivemind → Furniture Gallery
    /// </summary>
    public class FurnitureGalleryWindow : EditorWindow
    {
        // ── Serialized state (survives recompiles) ────────────────────────────────

        [SerializeField] private FurnitureRegistryScrObj registry;

        /// <summary>
        /// The radius of one hex cell in world units, as configured in your game.
        /// Used to map world-space sprite dimensions to the diagram's pixel space so
        /// the sprite appears at the correct size relative to the hex cells.
        /// e.g. if your Tilemap cell size is 1 × 1 units, set this to 0.5.
        /// </summary>
        [SerializeField] private float hexWorldRadius = 0.5f;

        // ── Layout constants ──────────────────────────────────────────────────────

        private const float CardWidth           = 210f;
        private const float CardSpacing         = 10f;
        private const float CombinedPanelHeight = 200f;  // sprite + footprint share this
        private const float HexSize             = 15f;   // pixel radius of each drawn hex cell

        private const float SpriteAlpha        = 0.85f;
        private const float HexWorldRadiusMin  = 0.1f;
        private const float HexWorldRadiusMax  = 5f;

        // ── Runtime state ─────────────────────────────────────────────────────────

        private SerializedObject   _serializedSelf;
        private SerializedProperty _registryProp;
        private SerializedProperty _hexWorldRadiusProp;
        private Vector2            _scroll;

        // ── Lazy styles ───────────────────────────────────────────────────────────

        private GUIStyle _cardStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private bool     _stylesInitialized;

        // ─────────────────────────────────────────────────────────────────────────
        //  Menu item
        // ─────────────────────────────────────────────────────────────────────────

        [MenuItem("Hivemind/Furniture Gallery")]
        public static void Open()
        {
            var window = GetWindow<FurnitureGalleryWindow>("Furniture Gallery");
            window.minSize = new Vector2(480f, 400f);
            window.Show();
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  Unity callbacks
        // ─────────────────────────────────────────────────────────────────────────

        private void OnEnable()
        {
            _serializedSelf  = new SerializedObject(this);
            _registryProp    = _serializedSelf.FindProperty("registry");
            _hexWorldRadiusProp = _serializedSelf.FindProperty("hexWorldRadius");
        }

        private void OnGUI()
        {
            EnsureStyles();
            _serializedSelf.Update();

            // ── Toolbar ───────────────────────────────────────────────────────────
            EditorGUILayout.Space(8f);
            EditorGUILayout.PropertyField(_registryProp, new GUIContent("Furniture Registry"));
            EditorGUILayout.Space(4f);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                new GUIContent("Hex Radius (u)",
                    "World-space radius of one hex cell in your game (e.g. 0.5 if your Tilemap cell size is 1×1 units).\n" +
                    "This is used to scale sprites proportionally to the hex grid diagram."),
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

            // ── Responsive column count ───────────────────────────────────────────
            int columns = Mathf.Max(1, Mathf.FloorToInt(
                (position.width - CardSpacing) / (CardWidth + CardSpacing)));

            // ── Scrollable card grid ──────────────────────────────────────────────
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

        // ─────────────────────────────────────────────────────────────────────────
        //  Card
        // ─────────────────────────────────────────────────────────────────────────

        private void DrawCard(FurnitureDefinitionScrObj def)
        {
            using var _ = new EditorGUILayout.VerticalScope(
                _cardStyle, GUILayout.Width(CardWidth), GUILayout.ExpandHeight(false));

            // Name & ID
            EditorGUILayout.LabelField(
                string.IsNullOrEmpty(def.furnitureName) ? "(unnamed)" : def.furnitureName,
                _titleStyle);
            EditorGUILayout.LabelField(def.id, _subtitleStyle);

            GUILayout.Space(4f);

            // Capability tags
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

            // Combined sprite + footprint panel
            Rect panelRect = GUILayoutUtility.GetRect(
                CardWidth, CombinedPanelHeight,
                GUILayout.ExpandWidth(false));

            DrawCombinedPanel(panelRect, def);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  Combined panel  (footprint hex grid  +  sprite overlay)
        // ─────────────────────────────────────────────────────────────────────────

        private void DrawCombinedPanel(Rect rect, FurnitureDefinitionScrObj def)
        {
            // Background
            EditorGUI.DrawRect(rect, new Color(0.13f, 0.13f, 0.13f));

            if (Event.current.type != EventType.Repaint) return;

            // ── Build cell list (always include pivot) ────────────────────────────
            var cells = new List<Vector2Int> { Vector2Int.zero };
            if (def.footprint != null)
                cells.AddRange(def.footprint);

            // ── Shared pixel centroid (centres the footprint in the panel) ────────
            Vector2 centroid = Vector2.zero;
            foreach (var cell in cells)
                centroid += AxialToPixel(cell, HexSize);
            centroid /= cells.Count;

            Vector2 origin = rect.center;

            // ── 1.  Draw hex cells ────────────────────────────────────────────────
            Handles.BeginGUI();

            foreach (var cell in cells)
            {
                Vector2 pixelPos = origin + AxialToPixel(cell, HexSize) - centroid;
                bool isPivot = cell == Vector2Int.zero;

                Color fill    = isPivot ? new Color(1.00f, 0.75f, 0.15f, 0.85f)
                                        : new Color(0.35f, 0.70f, 1.00f, 0.70f);
                Color outline = isPivot ? new Color(0.80f, 0.50f, 0.00f, 1.00f)
                                        : new Color(0.10f, 0.40f, 0.80f, 1.00f);

                DrawHex(pixelPos, HexSize, fill, outline);

                // Coordinate label
                string label = isPivot ? "⬡" : $"{cell.x},{cell.y}";
                var labelStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize  = 8,
                    normal    = { textColor = isPivot ? Color.black : new Color(0.9f, 0.9f, 0.9f) }
                };
                float lw = HexSize * 2f, lh = HexSize * 1.2f;
                GUI.Label(
                    new Rect(pixelPos.x - lw * 0.5f, pixelPos.y - lh * 0.5f, lw, lh),
                    label, labelStyle);
            }

            Handles.EndGUI();

            // ── 2.  Overlay sprite centred on the pivot screen position ───────────
            //
            // The pivot cell is always at axial (0,0), so its pixel offset before the
            // centroid shift is (0,0).  After the shift: origin - centroid.
            if (def.sprite != null)
            {
                Vector2 pivotScreen = origin - centroid;

                // World-space size of the sprite, derived purely from pixelsPerUnit.
                // No transform scale is applied — pixelsPerUnit is the sole size definition.
                float worldW = def.sprite.rect.width  / def.sprite.pixelsPerUnit;
                float worldH = def.sprite.rect.height / def.sprite.pixelsPerUnit;

                // Map world units → diagram pixels using the hex cell as the reference:
                //   HexSize pixels  =  hexWorldRadius world units
                //   ∴ pixelsPerWorldUnit = HexSize / hexWorldRadius
                float pixelsPerWorldUnit = HexSize / Mathf.Max(hexWorldRadius, 0.001f);
                float dispW = worldW * pixelsPerWorldUnit;
                float dispH = worldH * pixelsPerWorldUnit;

                // sprite.pivot is in texels from the bottom-left of the sprite rect.
                // Normalise it to [0,1] within the display dimensions.
                Vector2 normalizedPivot = new Vector2(
                    def.sprite.pivot.x / def.sprite.rect.width,
                    def.sprite.pivot.y / def.sprite.rect.height);

                // GUI uses Y-down, but sprite pivot.y=0 means bottom of the sprite.
                // So the top-left corner of the display rect is:
                //   x = pivotScreen.x  -  normalizedPivot.x * dispW
                //   y = pivotScreen.y  -  (1 - normalizedPivot.y) * dispH
                var spriteRect = new Rect(
                    pivotScreen.x - normalizedPivot.x * dispW,
                    pivotScreen.y - (1f - normalizedPivot.y) * dispH,
                    dispW, dispH);

                // UV coords for atlas-packed sprites (handles sprite sheets correctly)
                Texture2D tex = def.sprite.texture;
                Rect      uv  = def.sprite.textureRect;
                var texCoords = new Rect(
                    uv.x / tex.width,
                    uv.y / tex.height,
                    uv.width  / tex.width,
                    uv.height / tex.height);

                var prevColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, SpriteAlpha);
                GUI.DrawTextureWithTexCoords(spriteRect, tex, texCoords, alphaBlend: true);
                GUI.color = prevColor;
            }

            // ── 3.  Legend ────────────────────────────────────────────────────────
            DrawFootprintLegend(rect, def.sprite != null);
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  Legend
        // ─────────────────────────────────────────────────────────────────────────

        private static void DrawFootprintLegend(Rect containerRect, bool hasSprite)
        {
            const float swatchSize = 8f;
            const float legendH    = 14f;
            float legendY = containerRect.yMax - legendH - 4f;
            float x       = containerRect.x + 6f;

            void Swatch(Color color, string text, ref float cx)
            {
                EditorGUI.DrawRect(new Rect(cx, legendY + 3f, swatchSize, swatchSize), color);
                cx += swatchSize + 3f;
                GUI.Label(new Rect(cx, legendY, 55f, legendH), text, EditorStyles.miniLabel);
                cx += 58f;
            }

            Swatch(new Color(1f, 0.75f, 0.15f), "pivot",     ref x);
            Swatch(new Color(0.35f, 0.70f, 1f), "footprint", ref x);

            if (hasSprite)
            {
                EditorGUI.DrawRect(
                    new Rect(x, legendY + 3f, swatchSize, swatchSize),
                    new Color(0.55f, 0.55f, 0.55f));
                x += swatchSize + 3f;
                GUI.Label(new Rect(x, legendY, 55f, legendH), "sprite", EditorStyles.miniLabel);
            }
        }

        // ─────────────────────────────────────────────────────────────────────────
        //  Hex geometry helpers
        // ─────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Converts axial (q, r) to flat-top pixel offset.
        /// Y is negated so +r points upward on screen.
        /// </summary>
        private static Vector2 AxialToPixel(Vector2Int axial, float size)
        {
            float x =  size * 1.5f * axial.x;
            float y = -size * (Mathf.Sqrt(3f) * 0.5f * axial.x + Mathf.Sqrt(3f) * axial.y);
            return new Vector2(x, y);
        }

        /// <summary>Draws a filled flat-top hexagon. Must be inside Handles.BeginGUI/EndGUI.</summary>
        private static void DrawHex(Vector2 center, float size, Color fill, Color outline)
        {
            var verts = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float rad = Mathf.Deg2Rad * (60f * i); // flat-top: first vertex at 0°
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

        // ─────────────────────────────────────────────────────────────────────────
        //  UI helpers
        // ─────────────────────────────────────────────────────────────────────────

        private static void DrawTag(string label, bool enabled)
        {
            Color bg = enabled ? new Color(0.20f, 0.55f, 0.20f) : new Color(0.35f, 0.35f, 0.35f);
            var style = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                normal    = { textColor = Color.white }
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