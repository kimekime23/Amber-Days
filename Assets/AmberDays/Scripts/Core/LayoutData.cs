using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AmberDays
{
    /// <summary>
    /// scene_layout.json 데이터 모델. unity* 필드는 이미 Unity 좌표(1 unit = 1 m).
    /// 아직 쓰지 않는 섹션(lighting, timeOfDay 등)은 Raw로 남겨 두고 필요한 단계에서 모델링함.
    /// </summary>
    public class SceneLayout
    {
        public RoomData room;
        public List<FixtureData> fixedFixtures;
        public List<FurnitureData> furniture;
        public List<SeatData> seats;
        public List<CatSleepSpotData> catSleepSpots;
        public List<InteractableData> interactables;
        public PropsData props;
        public Dictionary<string, ItemData> items;
        public PlayerData player;
        public CatData cat;
        public CameraData camera;
        public LightingData lighting;
        public TimeOfDayData timeOfDay;
        public Dictionary<string, JToken> palette;
        public OutdoorData outdoor;

        public static SceneLayout Parse(string json) => JsonConvert.DeserializeObject<SceneLayout>(json);

        public Color PaletteColor(string key, Color fallback = default)
        {
            if (palette != null && palette.TryGetValue(key, out var tok) && tok.Type == JTokenType.String &&
                ColorUtility.TryParseHtmlString((string)tok, out var c))
                return c;
            return fallback;
        }

        public Color PaletteColor(string key, int index, Color fallback = default)
        {
            if (palette != null && palette.TryGetValue(key, out var tok) && tok is JArray arr && index < arr.Count &&
                ColorUtility.TryParseHtmlString((string)arr[index], out var c))
                return c;
            return fallback;
        }
    }

    public static class LayoutMath
    {
        public static Vector3 V3(float[] a) => a == null ? Vector3.zero : new Vector3(a[0], a.Length > 1 ? a[1] : 0f, a.Length > 2 ? a[2] : 0f);
        /// <summary>[x, z] 배열 → 바닥(y=0) 위의 점.</summary>
        public static Vector3 XZ(float[] a, float y = 0f) => a == null ? Vector3.zero : new Vector3(a[0], y, a[1]);
        public static Vector2 V2(float[] a) => a == null ? Vector2.zero : new Vector2(a[0], a[1]);

        public static Color Hex(string hex, Color fallback = default) =>
            !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
    }

    public class RoomData
    {
        public FloorRect floorUnity;
        public float floorTopY;
        public float wallHeight;
        public float wallThickness;
        public List<WallData> walls;
        public List<WindowData> windows;
        public FloorRect walkBoundsUnity;
        public RoofData invisibleRoofShadowCaster;
    }

    public class FloorRect
    {
        public float xMin, xMax, zMin, zMax;
    }

    public class WallData
    {
        public string id;
        public string innerPlane;
        public float[] spansX;
        public float[] spansZ;
    }

    public class WindowData
    {
        public string id;
        public string wall;
        public float[] xRangeUnity;
        public float[] zRange;
        public float[] yRange;
        public string mullions;
        public string curtain;

        public Vector2Int MullionGrid
        {
            get
            {
                var parts = (mullions ?? "1x1").Split('x');
                return new Vector2Int(int.Parse(parts[0]), int.Parse(parts[1]));
            }
        }
    }

    public class RoofData
    {
        public float[] centerUnity;
        public float[] size;
    }

    public class FootprintColliderData
    {
        public string type;          // "circle" | "box"
        public float[] center;       // [x, z]
        public float[] halfExtents;  // [hx, hz]
        public float radius;
    }

    public class FixtureData
    {
        public string id;
        public string label;
        public bool movable;
        public FootprintColliderData colliderUnity;
        public float approxHeight;
    }

    public class PoseData
    {
        public float[] position;
        public float rotationYDeg;
    }

    public class SizeData
    {
        public float width, height, depth;
    }

    public class BoundsData
    {
        public float[] min;
        public float[] max;
    }

    public class PointLightData
    {
        public float[] localPosition;
        public string color;
        public float distance;
        public float decay;
    }

    public class FurnitureData
    {
        public string id;
        public string label;
        public bool movable;
        public PoseData unity;
        public PoseData unityDefault;
        public SizeData sizeMeters;
        public BoundsData localBoundsUnity;
        public List<FootprintColliderData> collidersLocalUnity;
        public List<PointLightData> pointLightsLocalUnity;
        public float editSelectRadius;
        public bool isFlatRug;
    }

    public class SeatData
    {
        public string name;
        public string type;          // "chair" | "bed"
        public string furnitureId;
        public float[] seatUnity;
        public float facingYDegUnity;
        public float sitHeight;
        public float? lyingRootY;
        public float[] standUpUnity;
        public float[] interactUnity;
    }

    public class CatSleepSpotData
    {
        public string name;
        public string furnitureId;
        public float[] unity;
        public float[] approachUnity;
        public bool jumpNeeded;
    }

    public class InteractableData
    {
        public string name;
        public string seat;
        public float[] unity;
        public float reach;
        public bool reachWhileSeated;
        public float? seatedReachRadius;
        public float markerHeight;
    }

    public class FoodSourceData
    {
        public string type;
        public float[] unity;
    }

    public class MugData
    {
        public string name;
        public string furnitureId;
        public float[] localOnFurnitureUnity;
        public float[] unity;
    }

    public class PropsData
    {
        public List<FoodSourceData> foodSources;
        public List<MugData> mugs;
        public float[] diaryBookUnity;
        public float[] kettleUnity;
        public float[] treatJarUnity;
        public float[] fireCenterUnity;
        public float[] fireStandPointUnity;
        public float[] ovenFrontStandUnity;
        public float[] kettleStandUnity;
        public float[] shelfStandUnity;
        public float[] curtainStandUnity;
    }

    public class ItemData
    {
        public string name;
        public int hands;
        public string rawColor;
        public string cookedColor;
        public float? roastSeconds;
    }

    public class PlayerData
    {
        public float[] spawnUnity;
        public float spawnYawDegUnity;
        public float walkSpeed;
        public float runSpeed;
        public float radius;
        public float hipHeight;
    }

    public class CatData
    {
        public float radius;
        public float walkSpeed;
        public float followSpeed;
        public string startSpot;
        public string startState;
    }

    public class CameraData
    {
        public string projection;
        public float orthoSizeLandscape;
        public float[] eulerUnity;
        public float[] yawRangeDeg;
        public float[] pitchRangeDeg;
        public float distance;
        public JObject zoom;
    }

    /// <summary>lighting 섹션. 공식(sunPathThree, daylightFactor, lampsOnRule, lampIntensity)은 문자열이라 TimeOfDay 코드에 옮겨 둠.</summary>
    public class LightingData
    {
        public string tonemapping;
        public float exposureDay;
        public float exposureNight;
        public List<SunKeyData> sunKeys;
        public MoonData moon;
        public HemisphereData hemisphereAmbient;
        public FillLightData fillDirectional;
        public DeskLampData deskLampUnity;
        public List<BackgroundKeyData> backgroundGradientKeys;
    }

    public class SunKeyData
    {
        public float hour;
        public string color;
        public float intensity;
    }

    public class MoonData
    {
        public string color;
        public float intensity;
        public float[] directionFromUnity;
    }

    public class HemisphereData
    {
        public string daySky, dayGround, nightSky, nightGround;
        public float dayIntensity, nightIntensity;
    }

    public class ColorIntensityData
    {
        public string color;
        public float intensity;
    }

    public class FillLightData
    {
        public ColorIntensityData day;
        public ColorIntensityData night;
        public float[] directionFromUnity;
    }

    public class DeskLampData
    {
        public float[] position;
        public string color;
        public float distance;
    }

    public class BackgroundKeyData
    {
        public float hour;
        public string[] gradient;
    }

    public class TimeOfDayData
    {
        public float startHour;
        public float realSecondsPerGameHour;
        public float[] phaseButtonHours;
        public Dictionary<string, string> labels;
        public string sleepSkip;
    }

    public class TreeData
    {
        public string type;
        public float[] world;
        public float scale;
    }

    public class OutdoorData
    {
        public float groundY;
        public List<TreeData> trees;
    }
}
