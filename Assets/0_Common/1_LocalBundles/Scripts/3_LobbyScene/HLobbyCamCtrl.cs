using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HLobbyCamCtrl : MonoBehaviour
{
    /// <summary>
    /// 목적지
    /// </summary>
    private Vector3 _destinationPosition;

    /// <summary>
    /// 이동 속도
    /// </summary>
    public float moveSpeed;

    void Awake()
    {

    }

    void Start()
    {
        Initialized();
    }

    void Update()
    {
        transform.position = Vector3.Lerp(transform.position, _destinationPosition, Time.deltaTime * moveSpeed);
    }

    private void OnDestroy()
    {
        Destroy();
    }

    //[사용자 정의 함수]==================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================

    /// <summary>
    /// 목적지로 이동 함수
    /// </summary>
    public void GotoDestination(float positionX)
    {
        Vector3 destination = new Vector3(positionX, transform.position.y, transform.position.z);
        _destinationPosition = destination;
    }


    public void Initialized()
    {
        _destinationPosition = transform.position;
    }


    public void Destroy()
    {


    }
}
