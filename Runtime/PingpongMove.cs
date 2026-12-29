using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PingpongMove : MonoBehaviour
{
    public RectTransform rectTransform;
    public float startPositionX;
    public float endPositionX;
    public float speed;
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        // Implementation for ping-pong movement
        float pingPongValue = Mathf.PingPong(Time.time * speed, 1f); // Ping-pong value between 0 and 1
        float newPositionX = Mathf.Lerp(startPositionX, endPositionX, pingPongValue); // Interpolate between start and end positions
        rectTransform.anchoredPosition = new Vector2(newPositionX, rectTransform.anchoredPosition.y); // Update the X position while keeping the Y position unchanged
    }
}
