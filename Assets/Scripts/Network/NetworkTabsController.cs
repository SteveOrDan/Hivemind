using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Network
{
    /// <summary>
    ///     Top-right networking UI — two bookmark tabs that share a single state:
    ///     AllClosed       — both bookmarks parked above the canvas, only their buttons visible.
    ///     ConnectionOpen  — both bookmarks slid down, Connection ContentArea visible.
    ///     RequestsOpen    — both bookmarks slid down, Requests ContentArea visible.
    ///     Transitions:
    ///     AllClosed     ↔ ConnectionOpen : slide both bookmarks together
    ///     AllClosed     ↔ RequestsOpen   : slide both bookmarks together
    ///     ConnectionOpen ↔ RequestsOpen  : swap which ContentArea is active (no slide)
    ///     Each tab button has an Active sprite (shown when that tab's ContentArea is
    ///     the visible one) and an Inactive sprite (shown otherwise).
    ///     The Requests tab button is non-interactable when there are no pending join
    ///     requests. NetworkUI calls SetRequestsAvailable(true/false) to drive that.
    ///     If the Requests tab is visible and requests run out, the controller
    ///     transitions back to AllClosed.
    /// </summary>
    public class NetworkTabsController : MonoBehaviour
    {
        [Header("Connection bookmark")]
        [Tooltip("The ConnectionTab GameObject — the whole sliding bookmark RectTransform " +
                 "(contains ContentArea and the toggle button as children).")]
        [SerializeField]
        private RectTransform connectionTab;

        [Tooltip("The ConnectionTabButton — the toggle button at the bottom of the connection bookmark.")]
        [SerializeField]
        private Button connectionTabButton;

        [Tooltip("The Connection tab's ContentArea GameObject. Toggled active when the Connection " +
                 "tab is the visible one, inactive otherwise.")]
        [SerializeField]
        private GameObject connectionContentArea;

        [Tooltip("Sprite shown on the Connection button when the Connection tab's ContentArea is active.")]
        [SerializeField]
        private Sprite connectionTabActiveSprite;

        [Tooltip("Sprite shown on the Connection button when the Connection tab's ContentArea is inactive " +
                 "(either everything is closed, or the Requests tab is the visible one).")]
        [SerializeField]
        private Sprite connectionTabInactiveSprite;

        [Tooltip("anchoredPosition.y of the connection bookmark when it's OPEN (fully visible). Recommended: 0.")]
        [SerializeField]
        private float connectionOpenY;

        [Tooltip("anchoredPosition.y of the connection bookmark when it's CLOSED (only the button visible). " +
                 "Should equal the ContentArea height.")]
        [SerializeField]
        private float connectionClosedY = 280f;

        [Header("Requests bookmark")]
        [Tooltip("The RequestsTab GameObject — the whole sliding bookmark RectTransform " +
                 "(contains ContentArea and the toggle button as children).")]
        [SerializeField]
        private RectTransform requestsTab;

        [Tooltip("The RequestsTabButton — the toggle button at the bottom of the requests bookmark. " +
                 "Disabled when there are no pending join requests.")]
        [SerializeField]
        private Button requestsTabButton;

        [Tooltip("The Requests tab's ContentArea GameObject. Toggled active when the Requests tab is " +
                 "the visible one, inactive otherwise.")]
        [SerializeField]
        private GameObject requestsContentArea;

        [Tooltip("Sprite shown on the Requests button when the Requests tab's ContentArea is active.")] [SerializeField]
        private Sprite requestsTabActiveSprite;

        [Tooltip("Sprite shown on the Requests button when the Requests tab's ContentArea is inactive.")]
        [SerializeField]
        private Sprite requestsTabInactiveSprite;

        [Tooltip("anchoredPosition.y of the requests bookmark when it's OPEN. Recommended: 0.")] [SerializeField]
        private float requestsOpenY;

        [Tooltip("anchoredPosition.y of the requests bookmark when it's CLOSED.")] [SerializeField]
        private float requestsClosedY = 150f;

        [Header("Slide animation")]
        [Tooltip("How long, in seconds, the bookmarks take to slide between their open and closed " +
                 "positions. Both bookmarks animate simultaneously.")]
        [SerializeField]
        private float slideDuration = 0.25f;

        private Coroutine _connectionCoroutine;
        private Coroutine _requestsCoroutine;

        // Runtime state
        private State _state = State.AllClosed;

        #region Helpers

        private static void SetTabY(RectTransform tab, float y)
        {
            if (tab == null) return;
            tab.anchoredPosition = new Vector2(tab.anchoredPosition.x, y);
        }

        #endregion

        private enum State
        {
            AllClosed,
            ConnectionOpen,
            RequestsOpen
        }

        #region Unity lifecycle

        private void Awake()
        {
            if (connectionTabButton != null)
                connectionTabButton.onClick.AddListener(OnConnectionTabClicked);
            if (requestsTabButton != null)
                requestsTabButton.onClick.AddListener(OnRequestsTabClicked);
        }

        private void Start()
        {
            CloseAllTabs();

            // No pending requests yet — Requests tab button starts non-interactable.
            if (requestsTabButton != null)
                requestsTabButton.interactable = false;
        }

        private void OnDestroy()
        {
            if (connectionTabButton != null)
                connectionTabButton.onClick.RemoveListener(OnConnectionTabClicked);
            if (requestsTabButton != null)
                requestsTabButton.onClick.RemoveListener(OnRequestsTabClicked);
        }

        #endregion

        #region Public API (called by NetworkUI)

        /// <summary>
        ///     Enables / disables the Requests tab button. If the Requests tab is
        ///     currently the visible one and requests are no longer available, the
        ///     controller transitions back to AllClosed (sliding the bookmarks up).
        /// </summary>
        public void SetRequestsAvailable(bool available)
        {
            if (requestsTabButton != null)
                requestsTabButton.interactable = available;

            if (!available && _state == State.RequestsOpen)
                TransitionTo(State.AllClosed);
        }

        /// <summary>
        ///     Snaps both bookmarks closed. Called by NetworkUI when the session ends:
        ///     the UI is switched off right after, which would freeze a slide halfway.
        /// </summary>
        public void CloseAllTabs()
        {
            StopAllCoroutines();
            _state = State.AllClosed;
            SetTabY(connectionTab, connectionClosedY);
            SetTabY(requestsTab, requestsClosedY);
            ApplyVisualsForState();
        }

        #endregion

        #region Button handlers

        private void OnConnectionTabClicked()
        {
            switch (_state)
            {
                case State.AllClosed: TransitionTo(State.ConnectionOpen); break;
                case State.ConnectionOpen: TransitionTo(State.AllClosed); break;
                case State.RequestsOpen: TransitionTo(State.ConnectionOpen); break; // swap, no slide
            }
        }

        private void OnRequestsTabClicked()
        {
            switch (_state)
            {
                case State.AllClosed: TransitionTo(State.RequestsOpen); break;
                case State.RequestsOpen: TransitionTo(State.AllClosed); break;
                case State.ConnectionOpen: TransitionTo(State.RequestsOpen); break; // swap, no slide
            }
        }

        #endregion

        #region State transitions

        private void TransitionTo(State newState)
        {
            var oldState = _state;
            _state = newState;

            var wasOpen = oldState != State.AllClosed;
            var willBeOpen = newState != State.AllClosed;

            // Slide only when crossing the "is anything open" boundary.
            // Open ↔ Open (different tabs) just swaps content with no slide.
            if (wasOpen && !willBeOpen)
            {
                // The content stays visible until it has slid out of view
                AnimateBothBookmarks(false, ApplyVisualsForState);
                return;
            }

            if (wasOpen != willBeOpen)
                AnimateBothBookmarks(true);

            ApplyVisualsForState();
        }

        private void ApplyVisualsForState()
        {
            ApplyContentVisibilityForState();
            UpdateButtonSprites();
        }

        private void ApplyContentVisibilityForState()
        {
            SetContentVisibility(
                _state == State.ConnectionOpen,
                _state == State.RequestsOpen);
        }

        private void SetContentVisibility(bool connectionVisible, bool requestsVisible)
        {
            if (connectionContentArea != null) connectionContentArea.SetActive(connectionVisible);
            if (requestsContentArea != null) requestsContentArea.SetActive(requestsVisible);
        }

        private void UpdateButtonSprites()
        {
            ApplySprite(connectionTabButton,
                _state == State.ConnectionOpen ? connectionTabActiveSprite : connectionTabInactiveSprite);
            ApplySprite(requestsTabButton,
                _state == State.RequestsOpen ? requestsTabActiveSprite : requestsTabInactiveSprite);
        }

        private static void ApplySprite(Button button, Sprite sprite)
        {
            if (button == null || sprite == null) return;
            if (button.image != null) button.image.sprite = sprite;
        }

        #endregion

        #region Slide animation

        private void AnimateBothBookmarks(bool opening, Action onDone = null)
        {
            AnimateConnection(opening ? connectionOpenY : connectionClosedY, onDone);
            AnimateRequests(opening ? requestsOpenY : requestsClosedY);
        }

        private void AnimateConnection(float targetY, Action onDone)
        {
            if (connectionTab == null) return;
            if (_connectionCoroutine != null) StopCoroutine(_connectionCoroutine);
            _connectionCoroutine = StartCoroutine(AnimateAnchoredY(connectionTab, targetY, slideDuration, onDone));
        }

        private void AnimateRequests(float targetY)
        {
            if (requestsTab == null) return;
            if (_requestsCoroutine != null) StopCoroutine(_requestsCoroutine);
            _requestsCoroutine = StartCoroutine(AnimateAnchoredY(requestsTab, targetY, slideDuration));
        }

        private static IEnumerator AnimateAnchoredY(RectTransform rect, float targetY,
            float duration, Action onDone = null)
        {
            var startY = rect.anchoredPosition.y;
            var elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                rect.anchoredPosition = new Vector2(
                    rect.anchoredPosition.x,
                    Mathf.Lerp(startY, targetY, t));
                yield return null;
            }

            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, targetY);
            onDone?.Invoke();
        }

        #endregion
    }
}