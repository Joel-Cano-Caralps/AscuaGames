using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public class Mate : MonoBehaviour
{
    Vector3 vel;





    private void OnTriggerStay(Collider other)
    {
        if(other.gameObject.tag == "Mate" && !GetComponent<PlayerController>().IsGrounded())
        {
            print("iiin");
            Time.timeScale = 0.5f;
        }
    }
}
