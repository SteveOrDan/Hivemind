using UnityEngine;
using UnityEngine.U2D.Animation;
using UnityEngine.InputSystem;

public class BeeTest : MonoBehaviour
{
    [SerializeField] private SpriteResolver headResolver;

    void Update()
    {
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            headResolver.SetCategoryAndLabel("Head", "alt_honeybee");
        }
    }
}