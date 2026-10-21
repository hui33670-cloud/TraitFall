using System.Collections.Generic;



using TMPro;



using UnityEngine;







public enum E_StageMarkerType



{



    Start,



    Goal,



    Checkpoint



}







/// <summary>



/// 스테이지의 시작 지점 / 끝(골) 지점 / 중간 체크포인트를 월드에서 한눈에 구분되게 하는 표식.



/// 발판 윗면 중앙에 배치하면(오브젝트 원점 = 발판 윗면) 패드 + 기둥 문 + 빛기둥 + 문구를 코드로 생성합니다.



/// 체크포인트 타입은 플레이어가 닿으면 해당 위치를 낙하 리스폰 지점으로 등록합니다.



/// </summary>



public class HStageMarker : MonoBehaviour



{



    [Header("[종류]")]



    public E_StageMarkerType markerType = E_StageMarkerType.Start;



    [Tooltip("표시 문구. 비워두면 종류별 기본 문구(START / GOAL / CHECKPOINT)")]



    public string labelText = "";







    [Header("[머티리얼]")]



    [Tooltip("불투명 + 이미션 머티리얼(색은 코드에서 MaterialPropertyBlock으로 지정)")]



    public Material solidMaterial;



    [Tooltip("반투명 빛기둥 머티리얼")]



    public Material beamMaterial;







    [Header("[체크포인트 판정]")]



    public float triggerRadius = 2.8f;







    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");



    private static readonly int ColorId = Shader.PropertyToID("_Color");



    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");







    private static readonly Color StartColor = new Color(0.95f, 0.65f, 0.15f, 1f);



    private static readonly Color GoalColor = new Color(1.0f, 0.78f, 0.15f, 1f);



    private static readonly Color CheckpointIdleColor = new Color(0.3f, 0.55f, 0.75f, 1f);



    private static readonly Color CheckpointActiveColor = new Color(0.35f, 1.0f, 0.95f, 1f);







    private readonly List<Renderer> _solidRenderers = new List<Renderer>();



    private readonly List<Renderer> _beamRenderers = new List<Renderer>();



    private TextMeshPro _label;



    private MaterialPropertyBlock _block;



    private bool _isActivated;







    public bool IsActivated => _isActivated;







    private void Awake()



    {



        _block = new MaterialPropertyBlock();



        BuildVisuals();







        if (markerType == E_StageMarkerType.Checkpoint)



        {



            var trigger = gameObject.AddComponent<SphereCollider>();



            trigger.isTrigger = true;



            trigger.radius = triggerRadius;



            trigger.center = Vector3.up * 1.0f;



        }







        ApplyColors();



    }







    private void LateUpdate()



    {



        if (_label == null) return;







        Camera cam = Camera.main;



        if (cam == null && HQuarterViewCamera.I != null)



            cam = HQuarterViewCamera.I.GetComponent<Camera>();



        if (cam != null)



            _label.transform.rotation = cam.transform.rotation;



    }







    private void OnTriggerEnter(Collider other)



    {



        TryActivate(other);



    }







    private void OnTriggerStay(Collider other)



    {



        TryActivate(other);



    }







    private void TryActivate(Collider other)



    {



        if (markerType != E_StageMarkerType.Checkpoint || _isActivated) return;







        var player = other.GetComponent<HPlatformerPlayer>();



        if (player == null) player = other.GetComponentInParent<HPlatformerPlayer>();



        if (player == null) return;







        _isActivated = true;



        player.SetStageCheckpoint(transform.position + Vector3.up * 0.1f);



        ApplyColors();



        Debug.Log($"<color=cyan>[체크포인트]</color> '{name}' 등록 — 낙하 시 이 지점에서 부활합니다.");



    }







    /// <summary>스테이지 재시작 시 체크포인트를 미등록 상태로 되돌립니다.</summary>



    public void ResetMarker()



    {



        if (!_isActivated) return;



        _isActivated = false;



        ApplyColors();



    }







    private Color CurrentColor()



    {



        switch (markerType)



        {



            case E_StageMarkerType.Start: return StartColor;



            case E_StageMarkerType.Goal: return GoalColor;



            default: return _isActivated ? CheckpointActiveColor : CheckpointIdleColor;



        }



    }







    private string DefaultLabel()



    {



        switch (markerType)



        {



            case E_StageMarkerType.Start: return "START";



            case E_StageMarkerType.Goal: return "GOAL";



            default: return "CHECKPOINT";



        }



    }







    private void BuildVisuals()



    {



        // 이미 자식 비주얼이 생성되어 있으면 중복 생성 방지



        for (int i = transform.childCount - 1; i >= 0; i--)



        {



            Destroy(transform.GetChild(i).gameObject);



        }



        _solidRenderers.Clear();



        _beamRenderers.Clear();







        if (markerType == E_StageMarkerType.Goal)



        {



            // 결승점은 던전 성문(Wall_DoorStand + Door_Middle)이 문 역할을 하므로 상단 GOAL 텍스트만 표시



            CreateLabel(5.0f);



            return;



        }







        if (markerType == E_StageMarkerType.Start)

        {

            // [사용자 요청] 스타트 지점을 던전 느낌 나게 바꾸고 단순화

            var stoneMat = Resources.Load<Material>("Materials/M_DungeonAltar");



            // 1. 외곽 고대 석판 제단 원반 (어두운 던전 조각 석판 - 알타는 단색 페인트하지 않고 고유 텍스처 보존)

            GameObject altar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);

            altar.name = "DungeonStartAltar";

            var altCol = altar.GetComponent<Collider>();

            if (altCol != null) Destroy(altCol);

            altar.transform.SetParent(transform, false);

            altar.transform.localPosition = new Vector3(0f, 0.06f, 0f);

            altar.transform.localScale = new Vector3(4.4f, 0.10f, 4.4f);

            var aRend = altar.GetComponent<Renderer>();

            aRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            aRend.receiveShadows = false;

            if (stoneMat != null) aRend.sharedMaterial = stoneMat;



            // 2. 내부 룬 서클 링 & 코어 (은은한 던전 호박색/골드 룬 발광)

            AddPart(PrimitiveType.Cylinder, "RuneRing", new Vector3(0f, 0.12f, 0f), new Vector3(3.2f, 0.03f, 3.2f), false);

            AddPart(PrimitiveType.Cylinder, "RuneCore", new Vector3(0f, 0.14f, 0f), new Vector3(1.6f, 0.03f, 1.6f), false);



            // 3. 좌우 던전 횃불 배치

            var torchPrefab = Resources.Load<GameObject>("Prefabs/Torch.001");

            if (torchPrefab != null)

            {

                var tL = Instantiate(torchPrefab, transform);

                tL.name = "Torch_L";

                tL.transform.localPosition = new Vector3(-2.3f, 0.6f, 0f);

                tL.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                tL.transform.localScale = Vector3.one * 1.3f;



                var tR = Instantiate(torchPrefab, transform);

                tR.name = "Torch_R";

                tR.transform.localPosition = new Vector3(2.3f, 0.6f, 0f);

                tR.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

                tR.transform.localScale = Vector3.one * 1.3f;

            }



            // 거대한 네온 녹색 START 간판을 제거하여 단순하고 웅장한 던전 제단 조성

            return;

        }



        bool isCheckpoint = markerType == E_StageMarkerType.Checkpoint;



        float padDiameter = isCheckpoint ? 2.6f : 4.4f;







        // 발판 윗면에 깔리는 발광 패드



        AddPart(PrimitiveType.Cylinder, "Pad", new Vector3(0f, 0.04f, 0f), new Vector3(padDiameter, 0.02f, padDiameter), false);







        if (isCheckpoint)



        {



            // 깃대 + 깃발



            AddPart(PrimitiveType.Cube, "Pole", new Vector3(0f, 1.1f, 0f), new Vector3(0.12f, 2.2f, 0.12f), false);



            AddPart(PrimitiveType.Cube, "Flag", new Vector3(0.45f, 1.85f, 0f), new Vector3(0.9f, 0.5f, 0.06f), false);



            AddPart(PrimitiveType.Cylinder, "Beam", new Vector3(0f, 2.5f, 0f), new Vector3(1.4f, 2.5f, 1.4f), true);



        }







        CreateLabel(3.0f);



    }







    private void AddPart(PrimitiveType primitive, string partName, Vector3 localPosition, Vector3 localScale, bool isBeam)



    {



        GameObject part = GameObject.CreatePrimitive(primitive);



        part.name = partName;







        var collider = part.GetComponent<Collider>();



        if (collider != null) Destroy(collider);







        part.transform.SetParent(transform, false);



        part.transform.localPosition = localPosition;



        part.transform.localScale = localScale;







        var rend = part.GetComponent<Renderer>();



        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;



        rend.receiveShadows = false;



        if (isBeam)



            rend.enabled = false;







        Material mat = isBeam ? beamMaterial : solidMaterial;



        if (mat != null) rend.sharedMaterial = mat;







        (isBeam ? _beamRenderers : _solidRenderers).Add(rend);



    }







    private void CreateLabel(float height)



    {



        var labelObj = new GameObject("Label");



        labelObj.transform.SetParent(transform, false);



        labelObj.transform.localPosition = new Vector3(0f, height, 0f);







        _label = labelObj.AddComponent<TextMeshPro>();



        _label.alignment = TextAlignmentOptions.Center;



        _label.fontSize = markerType == E_StageMarkerType.Checkpoint ? 3.2f : 6.0f;



        _label.fontStyle = FontStyles.Bold;



        _label.text = string.IsNullOrEmpty(labelText) ? DefaultLabel() : labelText;







        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");



        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");



        if (font != null) _label.font = font;



    }







    private void ApplyColors()



    {



        Color color = CurrentColor();



        float emission = (markerType == E_StageMarkerType.Checkpoint && !_isActivated) ? 0.35f : 1.6f;







        foreach (var rend in _solidRenderers)



            Paint(rend, color, color * emission);







        Color beamColor = new Color(color.r, color.g, color.b, markerType == E_StageMarkerType.Checkpoint && !_isActivated ? 0.06f : 0.2f);



        foreach (var rend in _beamRenderers)



            Paint(rend, beamColor, beamColor * 0.6f);







        if (_label != null) _label.color = color;



    }







    private void Paint(Renderer rend, Color color, Color emission)



    {



        rend.GetPropertyBlock(_block);



        _block.SetColor(BaseColorId, color);



        _block.SetColor(ColorId, color);



        _block.SetColor(EmissionColorId, emission);



        rend.SetPropertyBlock(_block);



    }



}



