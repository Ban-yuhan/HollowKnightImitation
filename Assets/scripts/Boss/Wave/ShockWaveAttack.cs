using UnityEngine;

public class ShockWaveAttack : MonoBehaviour
{
    [SerializeField] private int damage = 2;
    [SerializeField] private float KnockbackForce = 3f;
    [SerializeField] private PlayerMovement playerMovement;

    private void Start()
    {
        if (playerMovement == null)
        {
            playerMovement = FindAnyObjectByType<PlayerMovement>();
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        CombatHitHelper.TryHitPlayer(
            collision.gameObject,
            transform.position,
            damage,
            KnockbackForce,
            ref playerMovement);
    }
}
