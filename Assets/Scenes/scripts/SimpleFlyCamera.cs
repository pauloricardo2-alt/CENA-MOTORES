using UnityEngine;

public class SimpleFlyCamera : MonoBehaviour
{
    public float moveSpeed = 5f;
    public float lookSpeed = 2f;
    public float sprintMultiplier = 2f;

    float rotX = 0f;
    float rotY = 0f;

    void Start()
    {
        Cursor.lockState = CursorLockMode.None; // cursor livre desde o início
        Cursor.visible = true;
        Vector3 angles = transform.eulerAngles;
        rotX = angles.y;
        rotY = angles.x;
    }

    void Update()
    {
        // Só gira a câmera enquanto o botão direito do mouse estiver pressionado
        if (Input.GetMouseButton(1))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            rotX += Input.GetAxis("Mouse X") * lookSpeed;
            rotY -= Input.GetAxis("Mouse Y") * lookSpeed;
            rotY = Mathf.Clamp(rotY, -90f, 90f);
            transform.eulerAngles = new Vector3(rotY, rotX, 0f);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Movimento WASD (continua funcionando sempre, independente do botão direito)
        float speed = moveSpeed * (Input.GetKey(KeyCode.LeftShift) ? sprintMultiplier : 1f);
        Vector3 move = Vector3.zero;

        if (Input.GetKey(KeyCode.W)) move += transform.forward;
        if (Input.GetKey(KeyCode.S)) move -= transform.forward;
        if (Input.GetKey(KeyCode.D)) move += transform.right;
        if (Input.GetKey(KeyCode.A)) move -= transform.right;
        if (Input.GetKey(KeyCode.E)) move += transform.up;
        if (Input.GetKey(KeyCode.Q)) move -= transform.up;

        transform.position += move.normalized * speed * Time.deltaTime;
    }
}