using System.Collections;
using UnityEngine;

public class BossPattern : MonoBehaviour
{
    private enum BossState
    {
        Idle,
        RandomJump,         // 1. 점프 (랜덤 위치)
        JumpSlam,           // 2. 점프 찍기 (플레이어 전방)
        BackJumpToBigSlam,  // 3. 백점프 착지 + 큰 찍기 연계
        BigSlamToWave,      // 4. 큰 찍기 + 쇼크웨이브
        Groggy              // 그로기/사망 상태
    }

    private int lastPatternIndex = 0;

    [Header("보스 활성화 및 생존 상태")]
    [SerializeField] private bool isActivated = false;
    private bool isAlive = true;

    [Header("현재 상태")]
    [SerializeField] private BossState currentState = BossState.Idle;

    [Header("보스 이동 및 점프 관련 변수")]
    [SerializeField] private float JumpForce = 10f;
    [SerializeField] private float MoveSpeed = 5f;
    [SerializeField] private float patternCooldown = 1.5f;

    [Header("맵 X축 범위")]
    [SerializeField] private float minX = 30f;
    [SerializeField] private float maxX = 57f;

    [Header("충격파 프리팹")]
    [SerializeField] private GameObject wavePrefab;
    [SerializeField] private Transform waveSpawnPoint;

    [Header("참조 컴포넌트")]
    [SerializeField] private Transform Player;
    [SerializeField] private Transform Footpoint;
    [SerializeField] private LayerMask GroundMask;
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private SpriteRenderer sr;
    [SerializeField] private Animator animator;

    [Header("애니메이션 파라미터")]
    [SerializeField] private string ParamJump = "Jump";
    [SerializeField] private string ParamJumpAttack = "JumpAttack";
    [SerializeField] private string ParamAnticipateJump = "AnticipateJump";
    [SerializeField] private string ParamAnticipateAttack = "AnticipateAttack";
    [SerializeField] private string ParamAttack = "Attack";
    [SerializeField] private string ParamJumpAttackUp = "JumpAttackUp";
    [SerializeField] private string ParamLand = "Land";

    private int hashJump;
    private int hashJumpAttack;
    private int hashAnticipateJump;
    private int hashAnticipateAttack;
    private int hashAttack;
    private int hashJumpAttackUp;
    private int hashLand;

    private CameraFollow2D cameraFollow;
    private bool isExecuting = false;

    private void Awake()
    {
        CacheComponents();
        CacheAnimatorHashes();
    }

    private void Start()
    {
        CacheComponents();
        StartCoroutine(FSMMainLoop());
    }

    private void CacheComponents()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (animator == null) animator = GetComponent<Animator>();

        if (Player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) Player = playerObj.transform;
        }

        if (cameraFollow == null && Camera.main != null)
        {
            cameraFollow = Camera.main.GetComponent<CameraFollow2D>();
        }
    }

    private void CacheAnimatorHashes()
    {
        hashJump = Animator.StringToHash(ParamJump);
        hashJumpAttack = Animator.StringToHash(ParamJumpAttack);
        hashAnticipateJump = Animator.StringToHash(ParamAnticipateJump);
        hashAnticipateAttack = Animator.StringToHash(ParamAnticipateAttack);
        hashAttack = Animator.StringToHash(ParamAttack);
        hashJumpAttackUp = Animator.StringToHash(ParamJumpAttackUp);
        hashLand = Animator.StringToHash(ParamLand);
    }

    public void ActivateBoss()
    {
        isActivated = true;
    }

    public void OnDie()
    {
        isAlive = false;
        isExecuting = false;
        currentState = BossState.Groggy;

        StopAllCoroutines();

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.excludeLayers = ~GroundMask; // 시체는 바닥하고만 충돌
        }
    }

    private IEnumerator FSMMainLoop()
    {
        yield return new WaitUntil(() => isActivated);

        while (isAlive)
        {
            if (!isExecuting)
            {
                LookAtPlayer();

                currentState = BossState.Idle;
                yield return new WaitForSeconds(patternCooldown);

                if (!isAlive) break;

                SelectRandomPattern();
                yield return StartCoroutine(ExecuteState(currentState));
            }

            yield return null;
        }
    }

    private void SelectRandomPattern()
    {
        int randomVal = Random.Range(1, 5);
        if (randomVal == lastPatternIndex)
        {
            randomVal = (randomVal % 4) + 1;
        }

        lastPatternIndex = randomVal;

        switch (randomVal)
        {
            case 1: currentState = BossState.RandomJump; break;
            case 2: currentState = BossState.JumpSlam; break;
            case 3: currentState = BossState.BackJumpToBigSlam; break;
            case 4: currentState = BossState.BigSlamToWave; break;
        }
    }

    private IEnumerator ExecuteState(BossState state)
    {
        isExecuting = true;

        switch (state)
        {
            case BossState.RandomJump:
                yield return StartCoroutine(PatternRandomJump());
                break;

            case BossState.JumpSlam:
                yield return StartCoroutine(PatternJumpSlam());
                break;

            case BossState.BackJumpToBigSlam:
                yield return StartCoroutine(PatternBackJumpToBigSlam());
                break;

            case BossState.BigSlamToWave:
                yield return StartCoroutine(PatternBigSlamToWave());
                break;
        }

        isExecuting = false;
    }

    #region FSM 패턴 상세 구현

    private IEnumerator PatternRandomJump()
    {
        LookAtPlayer();
        TriggerAnim(hashAnticipateJump);
        yield return new WaitForSeconds(0.55f);

        float targetX = Random.Range(minX + 0.5f, maxX - 0.5f);
        yield return StartCoroutine(ExecuteParabolicJump(targetX, JumpForce, hashJump));

        TriggerAnim(hashLand);
        cameraFollow?.TriggerShake(0.12f, 0.10f);
        yield return new WaitForSeconds(0.4f);
    }

    private IEnumerator PatternJumpSlam()
    {
        LookAtPlayer();
        TriggerAnim(hashAnticipateJump);
        yield return new WaitForSeconds(0.55f);

        float offset = 2.5f;
        float targetX = transform.position.x;
        if (Player != null)
        {
            targetX = (Player.position.x > transform.position.x)
                ? Player.position.x - offset
                : Player.position.x + offset;
        }
        targetX = Mathf.Clamp(targetX, minX, maxX);

        yield return StartCoroutine(ExecuteParabolicJump(targetX, JumpForce, hashJumpAttackUp));

        TriggerAnim(hashJumpAttack);
        cameraFollow?.TriggerShake(0.18f, 0.20f);
        yield return new WaitForSeconds(0.7f);
    }

    private IEnumerator PatternBackJumpToBigSlam()
    {
        LookAtPlayer();
        TriggerAnim(hashAnticipateJump);
        yield return new WaitForSeconds(0.5f);

        float backDir = -GetFacingDirection();
        float targetX = Mathf.Clamp(transform.position.x + (backDir * 4.0f), minX, maxX);

        yield return StartCoroutine(ExecuteParabolicJump(targetX, JumpForce * 0.8f, hashJump));

        TriggerAnim(hashLand);
        cameraFollow?.TriggerShake(0.10f, 0.08f);
        yield return new WaitForSeconds(0.15f);

        yield return StartCoroutine(PatternBigSlamToWave());
    }

    private IEnumerator PatternBigSlamToWave()
    {
        LookAtPlayer();
        TriggerAnim(hashAnticipateAttack);
        yield return new WaitForSeconds(0.75f);

        TriggerAnim(hashAttack);
        if (rb != null) rb.linearVelocity = Vector2.zero;
        cameraFollow?.TriggerShake(0.22f, 0.24f);

        if (wavePrefab != null && waveSpawnPoint != null)
        {
            float dir = GetFacingDirection();
            const int waveCount = 10;
            const float waveInterval = 0.02f;
            const float waveSpeed = 12f;

            for (int i = 0; i < waveCount; i++)
            {
                if (!isAlive) yield break;

                GameObject wave = Instantiate(wavePrefab, waveSpawnPoint.position, Quaternion.identity);
                wave.transform.localScale = new Vector3(dir, 1f, 1f);

                if (wave.TryGetComponent<WaveObject>(out WaveObject waveObj))
                {
                    waveObj.SetBounds(minX, maxX);
                }

                if (wave.TryGetComponent<Rigidbody2D>(out Rigidbody2D waveRb))
                {
                    waveRb.linearVelocity = new Vector2(dir * waveSpeed, 0f);
                }

                yield return new WaitForSeconds(waveInterval);
            }
        }

        ClampPosition();
        yield return new WaitForSeconds(0.8f);
    }

    /// <summary>
    /// 물리 엔진의 속도(linearVelocity)를 활용해 떨림 없는 자연스러운 포물선 점프 및 착지를 수행합니다.
    /// </summary>
    private IEnumerator ExecuteParabolicJump(float targetX, float verticalForce, int airborneTriggerHash)
    {
        if (rb == null) yield break;

        targetX = Mathf.Clamp(targetX, minX, maxX);
        float startX = rb.position.x;
        float gravity = Mathf.Max(0.1f, Mathf.Abs(Physics2D.gravity.y * rb.gravityScale));
        float expectedFlightTime = Mathf.Max(0.25f, (verticalForce / gravity) * 2f);
        float horizontalVelocity = (targetX - startX) / expectedFlightTime;

        TriggerAnim(airborneTriggerHash);
        rb.linearVelocity = new Vector2(horizontalVelocity, verticalForce);

        float airborneTimer = 0f;
        float maxSafetyTime = expectedFlightTime + 1.5f;

        while (airborneTimer < maxSafetyTime)
        {
            if (!isAlive) yield break;

            airborneTimer += Time.fixedDeltaTime;

            // 맵 좌우 경계에 닿으면 벽 마찰에 끼이지 않도록 수평 속도만 0으로 제한
            if ((rb.position.x <= minX && rb.linearVelocity.x < 0f) ||
                (rb.position.x >= maxX && rb.linearVelocity.x > 0f))
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            }

            // 최소 이륙 시간 이후 하강 중 지면 감지 시 착지 완료
            if (airborneTimer >= 0.15f && rb.linearVelocity.y <= 0.05f && IsGrounded())
            {
                break;
            }

            yield return new WaitForFixedUpdate();
        }

        rb.linearVelocity = Vector2.zero;
        ClampPosition();
    }

    #endregion

    #region 유틸리티 함수

    private void TriggerAnim(int triggerHash)
    {
        if (animator != null)
        {
            animator.SetTrigger(triggerHash);
        }
    }

    private void ClampPosition()
    {
        float clampedX = Mathf.Clamp(transform.position.x, minX, maxX);
        transform.position = new Vector3(clampedX, transform.position.y, transform.position.z);
    }

    private bool IsGrounded()
    {
        if (Footpoint == null) return true;
        return Physics2D.BoxCast(Footpoint.position, new Vector2(1.2f, 0.15f), 0f, Vector2.down, 0.35f, GroundMask);
    }

    private void LookAtPlayer()
    {
        if (Player == null) return;

        float sign = Player.position.x >= transform.position.x ? 1f : -1f;
        transform.localScale = new Vector3(sign, 1f, 1f);
    }

    private float GetFacingDirection()
    {
        return transform.localScale.x >= 0f ? 1f : -1f;
    }

    private void LateUpdate()
    {
        if (transform.position.x < minX || transform.position.x > maxX)
        {
            ClampPosition();
        }
    }

    #endregion
}
