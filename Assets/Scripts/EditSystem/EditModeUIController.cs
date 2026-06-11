using System.Collections;
using UnityEngine;

namespace EditSystem
{
    public class EditModeUIController : MonoBehaviour
    {
        // --- Private Variables ---------------------------------------------------------------------------------------

        private static readonly int OpenTrigger = Animator.StringToHash("Open");
        private static readonly int CloseTrigger = Animator.StringToHash("Close");

        [Header("References")] [SerializeField]
        private GameObject commonPanel;

        [SerializeField] private Animator commonPanelAnimator;

        [Space] [SerializeField] private GameObject cellPanel;

        [SerializeField] private Animator cellPanelAnimator;

        [Space] [SerializeField] private GameObject furniturePanel;

        [SerializeField] private Animator furniturePanelAnimator;

        [Space] [SerializeField] private GameObject workbenchPanel;

        [SerializeField] private Animator workbenchPanelAnimator;

        private Animator _activeSectionAnimator;
        private GameObject _activeSectionPanel;
        
        private void Awake()
        {
            // Edit-mode panels must animate even while the game is paused
            // (pause sets Time.timeScale = 0), so drive them on unscaled time.
            foreach (var a in new[] { commonPanelAnimator, cellPanelAnimator, furniturePanelAnimator, workbenchPanelAnimator })
                if (a != null) a.updateMode = AnimatorUpdateMode.UnscaledTime;
        }

        public void OnEnterEditMode(EditMode mode)
        {
            _activeSectionPanel = GetPanel(mode);
            _activeSectionAnimator = GetAnimator(mode);
            _activeSectionPanel.SetActive(true); // This was the last active panel so just setting it active is ok

            commonPanel.SetActive(true);
            commonPanelAnimator.SetTrigger(OpenTrigger);
        }

        public void OnEnterSpecificEditMode(EditMode mode)
        {
            _activeSectionPanel = GetPanel(mode);
            _activeSectionAnimator = GetAnimator(mode);

            // Activate and immediately snap to end of open animation so the panel is in its fully visible state
            // regardless of what state it was in when last deactivated
            _activeSectionPanel.SetActive(true);
            _activeSectionAnimator.Play("Open", 0, 1f);
            _activeSectionAnimator.Update(0f);

            commonPanel.SetActive(true);
            commonPanelAnimator.SetTrigger(OpenTrigger);
        }

        public void OnExitEditMode()
        {
            StartCoroutine(CloseAndDeactivate());
        }

        public void OnSwitchMode(EditMode mode)
        {
            StartCoroutine(SwitchSection(mode));
        }

        private IEnumerator CloseAndDeactivate()
        {
            commonPanelAnimator.SetTrigger(CloseTrigger);
            yield return new WaitForSecondsRealtime(GetClipLength(commonPanelAnimator, "Close"));

            commonPanel.SetActive(false);

            if (_activeSectionPanel != null)
                _activeSectionPanel.SetActive(false);

            _activeSectionPanel = null;
            _activeSectionAnimator = null;
        }

        private IEnumerator SwitchSection(EditMode mode)
        {
            var nextPanel = GetPanel(mode);
            var nextAnimator = GetAnimator(mode);

            _activeSectionAnimator.SetTrigger(CloseTrigger);
            yield return new WaitForSecondsRealtime(GetClipLength(_activeSectionAnimator, "Close"));
            _activeSectionPanel.SetActive(false);

            _activeSectionPanel = nextPanel;
            _activeSectionAnimator = nextAnimator;
            _activeSectionPanel.SetActive(true);
            _activeSectionAnimator.SetTrigger(OpenTrigger);
        }

        private float GetClipLength(Animator animator, string clipName)
        {
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                if (clip.name.Contains(clipName))
                    return clip.length;
            return 0f;
        }

        private GameObject GetPanel(EditMode mode)
        {
            return mode switch
            {
                EditMode.Cell => cellPanel,
                EditMode.Furniture => furniturePanel,
                EditMode.Workbench => workbenchPanel,
                _ => null
            };
        }

        private Animator GetAnimator(EditMode mode)
        {
            return mode switch
            {
                EditMode.Cell => cellPanelAnimator,
                EditMode.Furniture => furniturePanelAnimator,
                EditMode.Workbench => workbenchPanelAnimator,
                _ => null
            };
        }
    }
}