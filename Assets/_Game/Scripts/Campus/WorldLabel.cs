using TMPro;
using UnityEngine;

namespace BoneDash
{
    /// <summary>World-space text that always faces the camera (building names, levels, miner fill).</summary>
    public class WorldLabel : MonoBehaviour
    {
        public TextMeshPro text;
        Transform cam;

        void LateUpdate()
        {
            if (cam == null)
            {
                var c = Camera.main;
                if (c == null) return;
                cam = c.transform;
            }
            transform.rotation = cam.rotation;
        }

        public void Set(string s)
        {
            if (text != null && text.text != s) text.text = s;
        }
    }
}
