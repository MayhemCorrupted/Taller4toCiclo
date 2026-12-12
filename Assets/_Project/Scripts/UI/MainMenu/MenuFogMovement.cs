using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MenuFogMovement : MonoBehaviour
{
    public float speed = 0.01f;
    private Image fog;
    

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        fog = GetComponent<Image>();
    }

    // Update is called once per frame
    void Update()
    {
        Rect uv = fog.uvRect;
        uv.y += speed * Time.deltaTime;
        fog.uvRect = uv;
    }

    public void StartGame()
    {
        
        SceneManager.LoadScene("Stage1_Bosque");
        Destroy(fog);
    }

}
