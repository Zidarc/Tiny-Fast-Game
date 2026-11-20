using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BoneDash
{
    /// <summary>HUD button that switches the camera between the 2.5D view and the 3D chase view.</summary>
    [RequireComponent(typeof(Button))]
    public class ViewToggleButton : MonoBehaviour
    {
        TMP_Text label;

        void Awake()
        {
            label = GetComponentInChildren<TMP_Text>(true);
            GetComponent<Button>().onClick.AddListener(() =>
            {
                AudioManager.Play(Sfx.Click);
                if (IsoCameraFollow.Instance != null) IsoCameraFollow.Instance.ToggleView();
            });
        }

        void OnEnable() { IsoCameraFollow.ViewChanged += Refresh; Refresh(); }
        void OnDisable() => IsoCameraFollow.ViewChanged -= Refresh;
        void Start() => Refresh();

        /// <summary>Shows the view a tap switches to.</summary>
        void Refresh()
        {
            bool is3D = IsoCameraFollow.Instance != null ? IsoCameraFollow.Instance.thirdPerson : IsoCameraFollow.SavedView3D;
            if (label != null) label.text = is3D ? "2.5D" : "3D";
        }
    }
}
