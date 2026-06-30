using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public class HexLayoutGroup : LayoutGroup
    {
        public enum ExpansionDirection
        {
            LeftToRight,
            RightToLeft,
            TopToBottom,
            BottomToTop 
        }

        [Header("Growth Settings")]
        public ExpansionDirection expansionDirection = ExpansionDirection.LeftToRight;
        
        [Tooltip("For Left/Right: Max columns before wrapping. For Top/Bottom: Max rows before wrapping.")]
        public int constraintCount = 5;

        [Header("Hexagon Cell Settings")]
        public Vector2 cellSize = new Vector2(100f, 86.6f);
        public Vector2 spacing = Vector2.zero;

        public override void CalculateLayoutInputHorizontal()
        {
            base.CalculateLayoutInputHorizontal();
            CalculateHexLayout();
        }

        public override void CalculateLayoutInputVertical()
        {
            CalculateHexLayout();
        }

        public override void SetLayoutHorizontal() { }
        public override void SetLayoutVertical() { }

        private void CalculateHexLayout()
        {
            if (constraintCount <= 0) constraintCount = 1;

            int childCount = rectChildren.Count;

            // Base flat-topped hexagonal dimensions
            float xOffset = (cellSize.x * 0.75f) + spacing.x;
            float yOffset = cellSize.y + spacing.y;

            for (int i = 0; i < childCount; i++)
            {
                RectTransform child = rectChildren[i];

                int col;
                int row;

                // 1. Determine grid coordinates based on growth axis
                if (expansionDirection == ExpansionDirection.LeftToRight || expansionDirection == ExpansionDirection.RightToLeft)
                {
                    col = i % constraintCount;
                    row = i / constraintCount;
                }
                else // TopToBottom or BottomToTop
                {
                    row = i % constraintCount;
                    col = i / constraintCount;
                }

                // 2. Calculate raw distance from origin
                float xPos = col * xOffset;
                float yPos = row * yOffset;

                // 3. Flat-topped hex rule: Every odd column shifts vertically by half a cell height
                if (col % 2 != 0)
                {
                    yPos += yOffset * 0.5f;
                }

                // 4. Map distances to targeted expansion directions
                float finalX = 0f;
                float finalY = 0f;

                switch (expansionDirection)
                {
                    case ExpansionDirection.LeftToRight:
                        finalX = padding.left + xPos;
                        finalY = -padding.top - yPos;
                        break;

                    case ExpansionDirection.RightToLeft:
                        finalX = -padding.right - xPos;
                        finalY = -padding.top - yPos;
                        break;

                    case ExpansionDirection.TopToBottom:
                        finalX = padding.left + xPos;
                        finalY = -padding.top - yPos;
                        break;

                    case ExpansionDirection.BottomToTop:
                        finalX = padding.left + xPos;
                        finalY = padding.bottom + yPos;
                        break;
                }

                // 5. Apply layout settings to child
                m_Tracker.Add(this, child,
                    DrivenTransformProperties.Anchors |
                    DrivenTransformProperties.AnchoredPosition |
                    DrivenTransformProperties.SizeDelta);

                // Using center anchors ensures the container scale won't warp calculations
                child.anchorMin = new Vector2(0.5f, 0.5f);
                child.anchorMax = new Vector2(0.5f, 0.5f);
                child.pivot = new Vector2(0.5f, 0.5f);
                child.sizeDelta = cellSize;

                child.anchoredPosition = new Vector2(finalX, finalY);
            }
        }
    }
}