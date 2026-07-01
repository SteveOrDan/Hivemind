using UnityEngine;

namespace Bee
{
    /// <summary>
    ///     Mostra una stella sopra la testa dell'ape quando e' tra i preferiti.
    ///     Legge lo stato replicato <see cref="Bee.IsFavourite"/>, quindi la stella
    ///     appare su ogni client.
    ///
    ///     Wiring (a carico del prefab, vedi tabella nel messaggio):
    ///       - va su un GameObject figlio dedicato ("FavouriteStar"), posizionato
    ///         sopra la testa;
    ///       - il suo SpriteRenderer deve stare su un SORTING LAYER piu' alto
    /// </summary>
    public class BeeFavouriteMarker : MonoBehaviour
    {
        [Tooltip("L'ape a cui appartiene questa stella. Se lasciato vuoto viene " +
                 "risolto automaticamente risalendo ai parent.")]
        [SerializeField] private Bee bee;

        [Tooltip("SpriteRenderer della stella (il figlio posizionato sopra la testa).")]
        [SerializeField] private SpriteRenderer starRenderer;

        [Tooltip("Se attivo, la stella e' visibile SOLO al giocatore che possiede " +
                 "l'ape. Se disattivo (default) la vedono tutti i giocatori.")]
        [SerializeField] private bool onlyOwnerSeesStar;

        // Ultimo stato applicato, per reagire solo ai cambiamenti.
        private bool _shown;

        private void Awake()
        {
            if (bee == null) bee = GetComponentInParent<Bee>();
            if (starRenderer != null) starRenderer.enabled = false;
            _shown = false;
        }

        private void LateUpdate()
        {
            if (bee == null || starRenderer == null) return;

            var show = bee.IsFavourite;
            if (show && onlyOwnerSeesStar)
                show = bee.IsOwnedByLocalPlayer();

            if (show == _shown) return; // reagisci solo ai cambi
            _shown = show;
            starRenderer.enabled = show;
        }
    }
}