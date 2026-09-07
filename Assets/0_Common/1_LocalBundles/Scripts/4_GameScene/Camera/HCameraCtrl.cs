using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class HCameraCtrl : MonoBehaviour
{
    /// <summary>
    /// 따라다닐 대상 Transform
    /// </summary>
    public Transform targetTransform;


    /// <summary>
    /// SmoothDamp 보간용 속도 벡터
    /// </summary>
    public Vector3 followVelocity = Vector3.zero;


    /// <summary>
    /// 카메라 이동 속도
    /// </summary>
    public float followSpeed;

    /// <summary>
    /// 카메라 초기 위치
    /// </summary>
    private Vector3 _startPosition;

    void Awake()
    {

    }

    void Start()
    {
        Initialized();
    }

    void Update()
    {

        FollowTarget();
    }

    private void OnDestroy()
    {
        Destroy();
    }




    //[사용자 정의 함수]=====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================

    public void FollowTarget()
    {

        if (!targetTransform.IsUnityNull())
        {

            Vector3 destPosition = targetTransform.position;

            destPosition.y = _startPosition.y;
            destPosition.z += _startPosition.z;

            Vector3 targetPosition = Vector3.SmoothDamp(transform.position, destPosition, ref followVelocity, followSpeed);

            transform.position = targetPosition;
        }
    }
    
    
    
    public void Initialized()
    {
        _startPosition = transform.position;
    }


    public void Destroy()
    {


    }
}
