using UnityEngine;

public class MaseAttackController : MonoBehaviour
{
    [SerializeField] private GameObject JumpAttack;
    [SerializeField] private float JumpAttackDuration = 0.2f;

    private bool isJumpAttackActive;
    private float jumpAttackTimer;

    private void Start()
    {
        isJumpAttackActive = false;
        jumpAttackTimer = 0f;
    }

    private void Update()
    {
        if (!isJumpAttackActive) return;

        jumpAttackTimer += Time.deltaTime;
        if (jumpAttackTimer >= JumpAttackDuration)
        {
            InActiveJumpAttackHitBox();
        }
    }

    public void ActiveJumpAttackHitBox()
    {
        if (JumpAttack == null) return;

        jumpAttackTimer = 0f;
        JumpAttack.SetActive(true);
        isJumpAttackActive = true;
    }

    private void InActiveJumpAttackHitBox()
    {
        if (JumpAttack != null)
        {
            JumpAttack.SetActive(false);
        }
        isJumpAttackActive = false;
        jumpAttackTimer = 0f;
    }
}
