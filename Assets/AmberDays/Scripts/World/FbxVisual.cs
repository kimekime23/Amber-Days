using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// FBX 래퍼 표시. 원점 = 바닥 가운데, 자식 FBX 인스턴스에 local_rotation_y_deg 적용.
    /// variant는 같은 자리의 대체 모양(예: 다이어리 "open")을 구분할 때 씀.
    /// </summary>
    public class FbxVisual : MonoBehaviour
    {
        public string fbxFile;
        public float localRotationYDeg;
        public string variant;
    }
}
