using UnityEngine;

/// <summary>
/// 적/보스 히트박스에서 플레이어에게 데미지와 방향성 넉백을 안전하게 적용하는 공통 유틸리티입니다.
/// </summary>
public static class CombatHitHelper
{
    public static bool TryHitPlayer(
        GameObject targetObject,
        Vector3 attackerPosition,
        int damage,
        float knockbackForce,
        ref PlayerMovement cachedMovement)
    {
        if (targetObject == null || !targetObject.CompareTag("Player"))
        {
            return false;
        }

        if (!targetObject.TryGetComponent<IDamageable>(out IDamageable damageable))
        {
            return false;
        }

        if (cachedMovement == null)
        {
            targetObject.TryGetComponent(out cachedMovement);
        }

        if (cachedMovement != null)
        {
            float dirX = targetObject.transform.position.x >= attackerPosition.x ? 1f : -1f;
            cachedMovement.isKnockbacked = true;
            cachedMovement.ApplyKnockback(knockbackForce * dirX);
        }

        damageable.TakeDamage(damage);
        return true;
    }
}
