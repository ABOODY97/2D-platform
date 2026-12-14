using UnityEngine;

public class HazardZone : MonoBehaviour
{
    [SerializeField] private float damageAmount = 1.0f;
    [SerializeField] private bool isFallZone = false;

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHealth playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(damageAmount, isFallZone);
        }
    }
}