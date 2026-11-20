using UnityEngine;

namespace BoneDash
{
    public enum BuildingKind { Upgradable, Armory, Arena, Decor }

    /// <summary>
    /// A real FAST Karachi building in the tiny campus. Upgradable buildings grow and raise flags as they
    /// level up; the Armory (Sports Room) forges the knight's weapon; the Arena (Futsal ground) starts a fight.
    /// </summary>
    public class CampusBuilding : MonoBehaviour
    {
        public string id = "CS";
        public BuildingKind kind = BuildingKind.Upgradable;
        [Tooltip("Real FAST building name, e.g. CS BUILDING.")]
        public string displayName = "CS BUILDING";
        [Tooltip("Game role, e.g. MAIN HALL.")]
        public string role = "MAIN HALL";
        [Tooltip("The mesh that grows a little with every level.")]
        public Transform visual;
        [Tooltip("Flags raised on the roof: one more per level.")]
        public GameObject[] flags;
        public WorldLabel label;
        [Tooltip("World-space footprint used for the 'knight is next to me' test (set by the scene builder).")]
        public Vector3 footprintCenter;
        public Vector3 footprintSize = Vector3.one;
        [Tooltip("World yaw of the footprint rectangle (the village is turned so building fronts face the camera).")]
        public float footprintYaw;
        public float growPerLevel = 0.035f;

        Vector3 baseScale = Vector3.one;
        float pop;
        bool ready;

        public int Level => kind switch
        {
            BuildingKind.Upgradable => Economy.Level(id),
            BuildingKind.Armory => Economy.WeaponLevel,
            _ => 0,
        };

        void Awake()
        {
            if (visual != null) baseScale = visual.localScale;
            ready = true;
        }

        void Start() => Refresh(false);

        /// <summary>World point to footprint space (rectangle centred on 0, axis-aligned).</summary>
        Vector3 ToLocal(Vector3 p)
        {
            var d = p - footprintCenter;
            d.y = 0f;
            return Quaternion.Euler(0f, -footprintYaw, 0f) * d;
        }

        Vector3 ToWorld(Vector3 local)
        {
            var w = footprintCenter + Quaternion.Euler(0f, footprintYaw, 0f) * local;
            w.y = 0f;
            return w;
        }

        /// <summary>Horizontal distance from a point to the footprint (0 when standing inside it).</summary>
        public float DistanceTo(Vector3 p)
        {
            var b = new Bounds(Vector3.zero, new Vector3(footprintSize.x, 1f, footprintSize.z));
            return Mathf.Sqrt(b.SqrDistance(ToLocal(p)));
        }

        /// <summary>Point just outside the footprint, on the side closest to <paramref name="from"/>.</summary>
        public Vector3 ApproachPoint(Vector3 from, float margin)
        {
            var b = new Bounds(Vector3.zero, new Vector3(footprintSize.x + 2f * margin, 1f, footprintSize.z + 2f * margin));
            var l = ToLocal(from);
            var p = b.ClosestPoint(l);
            if (b.Contains(l))
            {
                // already inside: step to the nearest edge
                float dxMin = p.x - b.min.x, dxMax = b.max.x - p.x, dzMin = p.z - b.min.z, dzMax = b.max.z - p.z;
                float m = Mathf.Min(Mathf.Min(dxMin, dxMax), Mathf.Min(dzMin, dzMax));
                if (m == dxMin) p.x = b.min.x; else if (m == dxMax) p.x = b.max.x; else if (m == dzMin) p.z = b.min.z; else p.z = b.max.z;
            }
            return ToWorld(p);
        }

        /// <summary>Point in front of the building (the side that faces the camera).</summary>
        public Vector3 FrontPoint(float margin) => ToWorld(new Vector3(0f, 0f, footprintSize.z * 0.5f + margin));

        /// <summary>Corner of the footprint in world space (sx, sz = -1 or +1).</summary>
        public Vector3 Corner(float sx, float sz, float inset) =>
            ToWorld(new Vector3(sx * (footprintSize.x * 0.5f - inset), 0f, sz * (footprintSize.z * 0.5f - inset)));

        /// <summary>Updates flags, label and size. celebrate = play the level-up bounce.</summary>
        public void Refresh(bool celebrate)
        {
            int lvl = Level;
            if (flags != null)
                for (int i = 0; i < flags.Length; i++)
                    if (flags[i] != null) flags[i].SetActive(kind == BuildingKind.Upgradable && i < lvl - 1);
            if (label != null) label.Set(LabelText());
            if (celebrate) pop = 1f;
            ApplyScale();
        }

        string LabelText() => kind switch
        {
            BuildingKind.Upgradable => $"<size=65%>{displayName}</size>\n{role}  <color=#ffd34d>LV {Level}</color>",
            BuildingKind.Armory => $"<size=65%>{displayName}</size>\n{role}  <color=#7fe3ff>WEAPON LV {Level}</color>",
            BuildingKind.Arena => $"<size=65%>{displayName}</size>\n<color=#ff6b7a>{role}</color>",
            _ => displayName,
        };

        void ApplyScale()
        {
            if (visual == null || !ready) return;
            float grow = kind == BuildingKind.Upgradable ? 1f + growPerLevel * (Level - 1) : 1f;
            float bounce = 1f + 0.12f * Mathf.Sin(pop * Mathf.PI) * pop;
            visual.localScale = baseScale * (grow * bounce);
        }

        void Update()
        {
            if (pop <= 0f) return;
            pop = Mathf.Max(0f, pop - Time.deltaTime * 1.5f);
            ApplyScale();
        }
    }
}
