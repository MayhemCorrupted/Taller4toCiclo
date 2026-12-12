using UnityEngine;
using UnityEngine.UI;

public class MenuFogMovement : MonoBehaviour
{
    public float speed = 0.01f;
    private RawImage fog;
   
    void Start()
    {
        fog = GetComponent<RawImage>();
    }

    void Update()
    {
        Rect uv = fog.uvRect;
        uv.y += speed * Time.deltaTime;
        fog.uvRect = uv;
    }
}
