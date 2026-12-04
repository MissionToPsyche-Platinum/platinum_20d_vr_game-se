using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using PsycheVR.Audio;
using PsycheVR.Gameplay;
using PsycheVR.Kiosk;

namespace PsycheVR.Modes
{
    /// <summary>
    /// The screen the app opens on when the build's start mode is <see cref="GameMode.Select"/>: a card with
    /// two tiles, Story and Event. Pointing at a tile and squeezing the grip or the trigger starts that mode
    /// through <see cref="GameModeManager.SwitchTo"/>, which reloads the scene, so the chosen mode starts
    /// exactly as it does in a build that boots straight into it.
    ///
    /// The player stands on the Select <see cref="ModeStartPoint"/> in the Event room. Until a tile is
    /// chosen nothing else in the room responds: no hover, no grab, no teleport, and the hands push nothing.
    ///
    /// The card is built in code in the kiosk cards' palette and fonts (<see cref="KioskMessageStyle"/>), so no
    /// prefab carries it. A <see cref="ModeGate"/> on the parent keeps this object off in Story and Event.
    /// </summary>
    public sealed class ModeSelectScreen : MonoBehaviour
    {
        private const string LogPrefix = "[ModeSelectScreen]";
        private const float MillimetresPerMetre = 1000f;
        private const float Width = 680f, Height = 440f;            // mm
        private const float Margin = 36f;                             // mm
        private const float TileGap = 24f, TileHeight = 230f, TileBottom = 62f;
        private const float TileDepth = 30f;                          // mm, collider thickness
        private const float KickerSize = 15f, TitleSize = 44f, TileTitleSize = 54f, TileBodySize = 17f, HintSize = 15f;
        private const string Kicker = "T-MINUS PSYCHE";
        /// <summary>Longest wait (s, unscaled) for the headset's first tracked pose before leaving the card at its default height.</summary>
        private const float HeadWaitSeconds = 2f;

        [Header("Text")]
        [SerializeField] private string title = "Choose how to play";
        [SerializeField] private string storyTitle = "Story";
        [TextArea]
        [SerializeField] private string storyBody = "Live launch day, from the bedroom where it began to mission control.";
        [SerializeField] private string eventTitle = "Event";
        [TextArea]
        [SerializeField] private string eventBody = "A short visit to mission control: build the spacecraft before launch.";
        [SerializeField] private string hint = "Point at a choice and squeeze the grip or the trigger";

        [Header("Height")]
        [Tooltip("Where the player stands; its height is the floor. Unset: the card keeps its scene height.")]
        [SerializeField] private ModeStartPoint startPoint;
        [Tooltip("Headset camera whose height the card follows once, at start. Unset: Camera.main.")]
        [SerializeField] private Transform cameraTransform;
        [Tooltip("Lowest the card's centre may sit above the start point, in metres (a seated or short player).")]
        [SerializeField] private float minCentreHeight = 1.35f;
        [Tooltip("Highest the card's centre may sit above the start point, in metres.")]
        [SerializeField] private float maxCentreHeight = 1.75f;

        private readonly List<Tile> _tiles = new List<Tile>();
        private RoomLock _lock;
        private bool _chosen;
        private Material _materialInstance;

        /// <summary>True once a tile has been pressed; later presses are ignored.</summary>
        public bool HasChosen => _chosen;

        private sealed class Tile
        {
            public GameMode Mode;
            public Image Background;
            public TMP_Text Title, Body;
            public XRSimpleInteractable Interactable;
        }

        private void Start()
        {
            Build();
            _lock = new RoomLock(_tiles);
            _lock.Engage();
            StartCoroutine(MatchHeadHeight());
            Debug.Log($"{LogPrefix} Waiting for a choice.", this);
        }

        private void OnDestroy()
        {
            _lock?.Release();
            _lock = null;
            if (_materialInstance != null)
                Destroy(_materialInstance);
        }

#if UNITY_EDITOR
        // The simulator drives one controller at a time and has no pointer by default: 1 and 2 choose in the editor.
        private void Update()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) Choose(GameMode.Story);
            else if (keyboard.digit2Key.wasPressedThisFrame) Choose(GameMode.Event);
        }
#endif

        /// <summary>Starts <paramref name="mode"/>. Only Story and Event can be chosen, and only once.</summary>
        public void Choose(GameMode mode)
        {
            if (_chosen || mode == GameMode.Select)
                return;

            _chosen = true;
            Debug.Log($"{LogPrefix} {mode} chosen.", this);
            InteractionAudio.Play(InteractionSound.ButtonPress, transform.position);
            GameModeManager.SwitchTo(mode);
        }

        /// <summary>
        /// Puts the card's centre at the player's eye height, within limits, once the headset is tracked. Done once:
        /// a card that keeps moving is hard to point at.
        /// </summary>
        private IEnumerator MatchHeadHeight()
        {
            if (startPoint == null)
                yield break;
            float floor = startPoint.transform.position.y;
            Transform head = cameraTransform != null ? cameraTransform : Camera.main != null ? Camera.main.transform : null;
            if (head == null)
                yield break;

            for (float waited = 0f; head.localPosition == Vector3.zero && waited < HeadWaitSeconds; waited += Time.unscaledDeltaTime)
                yield return null;
            if (head.localPosition == Vector3.zero)
                yield break;

            Vector3 p = transform.position;
            p.y = Mathf.Clamp(head.position.y, floor + minCentreHeight, floor + maxCentreHeight);
            transform.position = p;
        }

        private void Build()
        {
            var style = KioskMessageStyle.Load();
            TMP_FontAsset titleFont = style != null ? style.TitleFont : null;
            TMP_FontAsset bodyFont = style != null ? style.BodyFont : null;

            var root = new GameObject("Card", typeof(RectTransform), typeof(Canvas));
            root.layer = gameObject.layer;
            var rect = (RectTransform)root.transform;
            rect.SetParent(transform, false);
            rect.localScale = Vector3.one / MillimetresPerMetre;
            rect.sizeDelta = new Vector2(Width, Height);
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            Fill(rect, "Background", MonitorPalette.Black);
            var band = Fill(rect, "Band", MonitorPalette.DarkPurple);
            Place(band.rectTransform, 0f, Height - 10f, Width, 10f);

            float column = Width - 2f * Margin;
            var kicker = Text(rect, "Kicker", bodyFont, KickerSize, TextAlignmentOptions.BottomLeft, MonitorPalette.Mustard, Kicker);
            kicker.characterSpacing = 6f;
            Place(kicker.rectTransform, Margin, 384f, column, 24f);

            var heading = Text(rect, "Title", titleFont, TitleSize, TextAlignmentOptions.BottomLeft, MonitorPalette.White, title);
            Place(heading.rectTransform, Margin, 318f, column, 62f);
            if (titleFont == null)
                _materialInstance = PlainWhite(heading);

            var rule = Fill(rect, "Rule", MonitorPalette.Mustard);
            Place(rule.rectTransform, Margin, 306f, column, 3f);

            float tileWidth = (column - TileGap) * 0.5f;
            _tiles.Add(BuildTile(rect, GameMode.Story, storyTitle, storyBody, Margin, tileWidth, titleFont, bodyFont));
            _tiles.Add(BuildTile(rect, GameMode.Event, eventTitle, eventBody, Margin + tileWidth + TileGap, tileWidth, titleFont, bodyFont));

            var footer = Text(rect, "Hint", bodyFont, HintSize, TextAlignmentOptions.Center, MonitorPalette.LightGrey, hint);
            Place(footer.rectTransform, Margin, 20f, column, 26f);
        }

        private Tile BuildTile(RectTransform card, GameMode mode, string heading, string body, float x, float width,
            TMP_FontAsset titleFont, TMP_FontAsset bodyFont)
        {
            var tile = new Tile { Mode = mode };
            var rt = MonitorUi.Child(card, mode + " Tile");
            Place(rt, x, TileBottom, width, TileHeight);
            rt.gameObject.layer = gameObject.layer;
            tile.Background = rt.gameObject.AddComponent<Image>();
            tile.Background.raycastTarget = false;

            tile.Title = Text(rt, "Title", titleFont, TileTitleSize, TextAlignmentOptions.Center, MonitorPalette.White, heading.ToUpperInvariant());
            Place(tile.Title.rectTransform, 12f, 118f, width - 24f, 84f);
            tile.Body = Text(rt, "Body", bodyFont, TileBodySize, TextAlignmentOptions.Top, MonitorPalette.LightGrey, body);
            Place(tile.Body.rectTransform, 18f, 18f, width - 36f, 92f);

            // The collider goes on before the interactable, which collects its colliders as it wakes.
            var box = rt.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(width * 0.5f, TileHeight * 0.5f, 0f);
            box.size = new Vector3(width, TileHeight, TileDepth);
            tile.Interactable = rt.gameObject.AddComponent<XRSimpleInteractable>();
            tile.Interactable.hoverEntered.AddListener(_ => Paint(tile, true));
            tile.Interactable.hoverExited.AddListener(_ => Paint(tile, tile.Interactable.isHovered));
            tile.Interactable.selectEntered.AddListener(_ => Choose(mode));
            Paint(tile, false);
            return tile;
        }

        private static void Paint(Tile tile, bool hovered)
        {
            tile.Background.color = hovered ? MonitorPalette.Mustard : MonitorPalette.DarkPurple;
            tile.Title.color = hovered ? MonitorPalette.Black : MonitorPalette.White;
            tile.Body.color = hovered ? MonitorPalette.Black : MonitorPalette.LightGrey;
        }

        /// <summary>Bottom-left anchored rectangle in card millimetres.</summary>
        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static Image Fill(RectTransform parent, string name, Color colour)
        {
            var rt = MonitorUi.Child(parent, name);
            MonitorUi.Stretch(rt);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Text(RectTransform parent, string name, TMP_FontAsset font, float size,
            TextAlignmentOptions align, Color colour, string text)
        {
            var label = MonitorUi.Child(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.fontSize = size;
            label.alignment = align;
            label.color = colour;
            label.raycastTarget = false;
            label.text = text;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        // The default font's shared material is black-faced with an underlay (see HandoverMessage.ApplyPlainWhite).
        private static Material PlainWhite(TMP_Text text)
        {
            Material material = text.fontMaterial;
            material.SetColor(ShaderUtilities.ID_FaceColor, MonitorPalette.White);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            material.DisableKeyword(ShaderUtilities.Keyword_Outline);
            material.DisableKeyword(ShaderUtilities.Keyword_Underlay);
            text.UpdateMeshPadding();
            return material;
        }

        /// <summary>
        /// Lets the hands reach the two tiles and nothing else: a hover and select filter on every interaction
        /// manager, plus <see cref="HandPhysics.Locked"/> so the hand colliders push and slap nothing.
        /// </summary>
        private sealed class RoomLock : IXRHoverFilter, IXRSelectFilter
        {
            private readonly HashSet<IXRInteractable> _allowed = new HashSet<IXRInteractable>();
            private XRInteractionManager[] _managers;

            public RoomLock(IEnumerable<Tile> tiles)
            {
                foreach (var tile in tiles)
                    _allowed.Add(tile.Interactable);
            }

            public bool canProcess => true;

            public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => _allowed.Contains(interactable);

            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => _allowed.Contains(interactable);

            public void Engage()
            {
                _managers = Object.FindObjectsByType<XRInteractionManager>(FindObjectsSortMode.None);
                foreach (var manager in _managers)
                {
                    manager.hoverFilters.Add(this);
                    manager.selectFilters.Add(this);
                }
                HandPhysics.Locked = true;
            }

            public void Release()
            {
                if (_managers != null)
                    foreach (var manager in _managers)
                    {
                        if (manager == null) continue;
                        manager.hoverFilters.Remove(this);
                        manager.selectFilters.Remove(this);
                    }
                _managers = null;
                HandPhysics.Locked = false;
            }
        }
    }
}
