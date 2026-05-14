using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.U2D.Animation;

namespace Bee.BeeSprite
{
    public class BeeTest : MonoBehaviour
    {
        [SerializeField] private SpriteResolver headResolver;

        private void Update()
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame) headResolver.SetCategoryAndLabel("Head", "alt_honeybee");
        }
    }
}