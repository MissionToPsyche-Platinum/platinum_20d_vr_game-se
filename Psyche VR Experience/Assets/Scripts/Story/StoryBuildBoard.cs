using UnityEngine;
using PsycheVR.Gameplay;
using PsycheVR.Kiosk;

namespace PsycheVR.Story
{
    /// <summary>
    /// The bedroom puzzle board's link to the story (TG-409). The board is the same designed display as the
    /// Event room's (<see cref="PuzzleBoardScreen"/>); this gives its completion page the story's wording
    /// (<see cref="StoryText.BuildComplete"/>) and shows that page when the bedroom spacecraft is finished.
    ///
    /// It owns the bedroom puzzle's <see cref="PuzzleCompletion"/>, created in Awake and scoped to
    /// <see cref="puzzleRoot"/>. <see cref="StoryDirector"/> looks for a watcher with that scope in its Start and
    /// reuses it, so the board and the story hear the same completion. In Event mode nobody is in the bedroom and
    /// the watcher simply never fires.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoryBuildBoard : MonoBehaviour
    {
        [Tooltip("Story wording; the completion page shows its Build Complete line.")]
        [SerializeField] private StoryText storyText;
        [Tooltip("The bedroom board's display.")]
        [SerializeField] private PuzzleBoardScreen board;
        [Tooltip("The bedroom board's page manager, told to show the completion page.")]
        [SerializeField] private InstructionTextManager pages;
        [Tooltip("Root of the bedroom puzzle; only its snap zones count. Unset: this object.")]
        [SerializeField] private Transform puzzleRoot;

        private PuzzleCompletion _completion;

        private void Awake()
        {
            if (board != null && storyText != null)
                board.CompleteTitle = storyText.BuildComplete;

            _completion = GetComponent<PuzzleCompletion>();
            if (_completion == null)
            {
                _completion = gameObject.AddComponent<PuzzleCompletion>();
                _completion.SetPuzzleRoot(puzzleRoot != null ? puzzleRoot : transform);
            }
            _completion.Completed += ShowComplete;
        }

        private void OnDestroy()
        {
            if (_completion != null)
                _completion.Completed -= ShowComplete;
        }

        private void ShowComplete()
        {
            if (pages != null)
                pages.ShowComplete();
        }
    }
}
