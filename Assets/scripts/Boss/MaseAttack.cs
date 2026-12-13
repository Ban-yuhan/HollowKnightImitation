using UnityEngine;

public class MaseAttack : MonoBehaviour
{
    [SerializeField] private int damage = 2;
    [SerializeField] private float KnockbackForce = 3f;
    [SerializeField] private PlayerMovement playerMovement;

    private void Start()
    {
        gameObject.SetActive(false);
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
