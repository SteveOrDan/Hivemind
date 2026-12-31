using Input;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bee.Combat
{
    /// <summary>
    ///     Select a bee, press the key (default F) to send it to fight the hornet.
    ///     Press again to recall it. The server decides engaged/not, so this just
    ///     requests a toggle.
    /// </summary>
    public class HornetCommandInput : MonoBehaviour
    {
        [SerializeField] private Key sendKey = Key.F;

        private void Update()
        {
            if (Keyboard.current == null) return;
            if (!Keyboard.current[sendKey].wasPressedThisFrame || !InputManager.Instance.Game.enabled) return;

            var mgr = HornetEventManager.Instance;
            if (mgr == null || !mgr.EventActive) return;

            var bee = BeeClickHandler.CurrentSelectedBee;
            if (bee == null) return;

            var no = bee.GetComponent<NetworkObject>();
            if (no == null) return;

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                mgr.ToggleBeeFight(bee);
            else
                mgr.RequestToggleBeeServerRpc(no.NetworkObjectId);
        }
    }
}