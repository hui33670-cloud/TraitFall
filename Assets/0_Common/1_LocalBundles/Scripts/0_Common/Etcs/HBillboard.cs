using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 카메라를 바라보게 하는 클래스
/// </summary>
public class HBillboard : MonoBehaviour
{
    /// <summary>
    /// 바라볼 카메라 Transform
    /// </summary>
	public Transform cameraTransform;

    void LateUpdate()
    {
		transform.LookAt(transform.position + cameraTransform.forward);
    }
}
