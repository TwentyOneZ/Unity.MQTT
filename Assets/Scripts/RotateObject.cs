using UnityEngine;

public class RotateObject : MonoBehaviour
{
    public float speed = 60.0f;

    public enum Coordinates
    {
        LOCAL,
        GLOBAL

    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }
    public Coordinates space = Coordinates.LOCAL;
    // Update is called once per frame
    void Update()
    {
        transform.Rotate(Vector3.up * speed * Time.deltaTime,
            (space == Coordinates.LOCAL) ? Space.Self : Space.World);
    }
}
