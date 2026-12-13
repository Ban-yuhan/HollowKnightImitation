using UnityEngine;

public class DumyAttack : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float KnockbackForce = 3f;
    [SerializeField] private PlayerMovement playerMovement;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        CombatHitHelper.TryHitPlayer(
            collision.gameObject,
            transform.position,
            damage,
            KnockbackForce,
            ref playerMovement);
    }
}
