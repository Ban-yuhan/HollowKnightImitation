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
        RunCharge,          // 5. 돌진 후 내려찍기
        RageSlam,           // 6. 분노 양쪽 쾅쾅 난타 + 천장 돌덩이 낙하
        Groggy              // 그로기/사망 상태
    }

    private int lastPatternIndex = 0;

    [Header("보스 활성화 및 생존 상태")]
    [SerializeField] private bool isActivated = false;
    private bool isAlive = true;
    private bool isStaggered = false;
    private bool pendingRagePattern = false;
    private int currentPhase = 1;

    [Header("현재 상태")]
    [SerializeField] private BossState currentState = BossState.Idle;

    [Header("보스 이동 및 점프 관련 변수")]
    [SerializeField] private float JumpForce = 10f;
    [SerializeField] private float MoveSpeed = 6.5f;
    [SerializeField] private float patternCooldown = 1.4f;

    [Header("맵 X축 범위")]
    [SerializeField] private float minX = 30f;
    [SerializeField] private float maxX = 57f;

    [Header("충격파 및 낙하 돌덩이 설정")]
    [SerializeField] private GameObject wavePrefab;
    [SerializeField] private Transform waveSpawnPoint;
    [SerializeField] private Sprite fallingRockSprite;
    [SerializeField] private float rockSpawnHeight = 7.4f;
    [SerializeField] private float arenaRightCap = 44.5f;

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
    [SerializeField] private string ParamStagger = "Stagger";
    [SerializeField] private string ParamRecover = "Recover";
    [SerializeField] private string ParamRageSlam = "RageSlam";
    [SerializeField] private string ParamRun = "Run";

    private int hashJump;
    private int hashJumpAttack;
    private int hashAnticipateJump;
    private int hashAnticipateAttack;
    private int hashAttack;
    private int hashJumpAttackUp;
    private int hashLand;
    private int hashStagger;
    private int hashRecover;
    private int hashRageSlam;
    private int hashRun;

    private CameraFollow2D cameraFollow;
    private Coroutine mainLoopCoroutine;
    private bool isExecuting = false;

    private void Awake()
    {
        CacheComponents();
        CacheAnimatorHashes();
    }

    private void Start()
    {
        CacheComponents();
        mainLoopCoroutine = StartCoroutine(FSMMainLoop());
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
        hashStagger = Animator.StringToHash(ParamStagger);
        hashRecover = Animator.StringToHash(ParamRecover);
        hashRageSlam = Animator.StringToHash(ParamRageSlam);
        hashRun = Animator.StringToHash(ParamRun);
    }

    private float EffectiveMaxX => Mathf.Min(maxX, arenaRightCap);

    private float GetPhaseTempoMultiplier()
    {
        if (currentPhase >= 3) return 0.65f;
        if (currentPhase == 2) return 0.80f;
        return 1.0f;
    }

    public void ActivateBoss()
    {
        isActivated = true;
    }

    public void EnterStagger()
    {
        if (!isAlive || isStaggered) return;

        isStaggered = true;
        isExecuting = false;
        currentState = BossState.Groggy;

        StopAllCoroutines();
        if (animator != null) animator.SetBool(hashRun, false);

        // 뒤로 대굴 굴러 넘어지며 투구가 열리는 연출
        if (rb != null)
        {
            float knockDir = -GetFacingDirection();
            rb.linearVelocity = new Vector2(knockDir * 5.2f, 4.2f);
        }

        TriggerAnim(hashStagger);
        StartCoroutine(StaggerSettleRoutine());
    }

    private IEnumerator StaggerSettleRoutine()
    {
        yield return new WaitForSeconds(0.42f);
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
    }

    public void RecoverFromStagger(int newPhase)
    {
        if (!isAlive) return;

        currentPhase = Mathf.Clamp(newPhase, 1, 3);
        isStaggered = false;
        pendingRagePattern = true;

        StopAllCoroutines();
        StartCoroutine(RecoverAndResumeRoutine());
    }

    private IEnumerator RecoverAndResumeRoutine()
    {
        if (rb != null) rb.linearVelocity = Vector2.zero;
        TriggerAnim(hashRecover);
        yield return new WaitForSeconds(0.48f);

        mainLoopCoroutine = StartCoroutine(FSMMainLoop());
    }

    public void OnDie()
    {
        isAlive = false;
        isStaggered = false;
        isExecuting = false;
        currentState = BossState.Groggy;

        StopAllCoroutines();
        if (animator != null) animator.SetBool(hashRun, false);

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
            if (isStaggered)
            {
                yield return null;
                continue;
            }

            if (!isExecuting)
            {
                LookAtPlayer();

                if (pendingRagePattern)
                {
                    pendingRagePattern = false;
                    currentState = BossState.RageSlam;
                    yield return StartCoroutine(ExecuteState(currentState));
                    continue;
                }

                currentState = BossState.Idle;
                yield return new WaitForSeconds(patternCooldown * GetPhaseTempoMultiplier());

                if (!isAlive || isStaggered) continue;

                SelectNextPattern();
                yield return StartCoroutine(ExecuteState(currentState));
            }

            yield return null;
        }
    }

    private void SelectNextPattern()
    {
        float distToPlayer = Player != null ? Mathf.Abs(Player.position.x - transform.position.x) : 5f;
        int maxOption = currentPhase >= 2 ? 6 : 5;
        int chosen = Random.Range(1, maxOption + 1);

        // 너무 가까우면 백점프 연계 비중 증가, 멀면 돌진/도약 비중 증가
        if (distToPlayer < 2.8f && Random.value < 0.45f) chosen = 3;
        else if (distToPlayer > 7.5f && Random.value < 0.45f) chosen = 5;

        if (chosen == lastPatternIndex)
        {
            chosen = (chosen % maxOption) + 1;
        }

        lastPatternIndex = chosen;

        switch (chosen)
        {
            case 1: currentState = BossState.RandomJump; break;
            case 2: currentState = BossState.JumpSlam; break;
            case 3: currentState = BossState.BackJumpToBigSlam; break;
            case 4: currentState = BossState.BigSlamToWave; break;
            case 5: currentState = BossState.RunCharge; break;
            case 6: currentState = BossState.RageSlam; break;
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

            case BossState.RunCharge:
                yield return StartCoroutine(PatternRunCharge());
                break;

            case BossState.RageSlam:
                yield return StartCoroutine(PatternRageSlam());
                break;
        }

        isExecuting = false;
    }

    #region FSM 패턴 상세 구현

    private IEnumerator PatternRandomJump()
    {
        LookAtPlayer();
        TriggerAnim(hashAnticipateJump);
        yield return new WaitForSeconds(0.50f * GetPhaseTempoMultiplier());

        float targetX = Random.Range(minX + 0.5f, EffectiveMaxX - 0.5f);
        yield return StartCoroutine(ExecuteParabolicJump(targetX, JumpForce, hashJump));

        TriggerAnim(hashLand);
        cameraFollow?.TriggerShake(0.12f, 0.10f);
        yield return new WaitForSeconds(0.35f * GetPhaseTempoMultiplier());
    }

    private IEnumerator PatternJumpSlam()
    {
        LookAtPlayer();
        TriggerAnim(hashAnticipateJump);
        yield return new WaitForSeconds(0.50f * GetPhaseTempoMultiplier());

        float offset = 2.4f;
        float targetX = transform.position.x;
        if (Player != null)
        {
            targetX = (Player.position.x > transform.position.x)
                ? Player.position.x - offset
                : Player.position.x + offset;
        }
        targetX = Mathf.Clamp(targetX, minX, EffectiveMaxX);

        yield return StartCoroutine(ExecuteParabolicJump(targetX, JumpForce, hashJumpAttackUp));

        TriggerAnim(hashJumpAttack);
        cameraFollow?.TriggerShake(0.20f, 0.22f);

        // 2페이즈 이상에서는 도약 착지 충격으로 천장에서 돌덩이 1~2개 낙하
        if (currentPhase >= 2)
        {
            SpawnCeilingRocks(currentPhase >= 3 ? 2 : 1);
        }

        yield return new WaitForSeconds(0.65f * GetPhaseTempoMultiplier());
    }

    private IEnumerator PatternBackJumpToBigSlam()
    {
        LookAtPlayer();
        TriggerAnim(hashAnticipateJump);
        yield return new WaitForSeconds(0.45f * GetPhaseTempoMultiplier());

        float backDir = -GetFacingDirection();
        float targetX = Mathf.Clamp(transform.position.x + (backDir * 4.2f), minX, EffectiveMaxX);

        yield return StartCoroutine(ExecuteParabolicJump(targetX, JumpForce * 0.8f, hashJump));

        TriggerAnim(hashLand);
        cameraFollow?.TriggerShake(0.10f, 0.08f);
        yield return new WaitForSeconds(0.14f * GetPhaseTempoMultiplier());

        yield return StartCoroutine(PatternBigSlamToWave());
    }

    private IEnumerator PatternBigSlamToWave()
    {
        LookAtPlayer();
        TriggerAnim(hashAnticipateAttack);
        yield return new WaitForSeconds(0.68f * GetPhaseTempoMultiplier());

        TriggerAnim(hashAttack);
        if (rb != null) rb.linearVelocity = Vector2.zero;
        cameraFollow?.TriggerShake(0.22f, 0.24f);

        if (wavePrefab != null && waveSpawnPoint != null)
        {
            float dir = GetFacingDirection();
            const int waveCount = 10;
            const float waveInterval = 0.02f;
            float waveSpeed = currentPhase >= 3 ? 15f : (currentPhase == 2 ? 13.5f : 12f);

            for (int i = 0; i < waveCount; i++)
            {
                if (!isAlive || isStaggered) yield break;

                GameObject wave = Instantiate(wavePrefab, waveSpawnPoint.position, Quaternion.identity);
                wave.transform.localScale = new Vector3(dir, 1f, 1f);

                if (wave.TryGetComponent<WaveObject>(out WaveObject waveObj))
                {
                    waveObj.SetBounds(minX, EffectiveMaxX);
                }

                if (wave.TryGetComponent<Rigidbody2D>(out Rigidbody2D waveRb))
                {
                    waveRb.linearVelocity = new Vector2(dir * waveSpeed, 0f);
                }

                yield return new WaitForSeconds(waveInterval);
            }
        }

        ClampPosition();
        yield return new WaitForSeconds(0.72f * GetPhaseTempoMultiplier());
    }

    /// <summary>플레이어 쪽으로 빠르게 달려가 거리를 좁힌 뒤 근접 내려찍기를 연계한다.</summary>
    private IEnumerator PatternRunCharge()
    {
        LookAtPlayer();
        if (animator != null) animator.SetBool(hashRun, true);

        float dir = GetFacingDirection();
        float speed = MoveSpeed * (currentPhase >= 3 ? 1.35f : (currentPhase == 2 ? 1.18f : 1.0f));
        float runTimer = 0f;
        float maxRunTime = 0.85f;

        while (runTimer < maxRunTime && isAlive && !isStaggered)
        {
            runTimer += Time.fixedDeltaTime;
            if (rb != null)
            {
                rb.linearVelocity = new Vector2(dir * speed, rb.linearVelocity.y);
            }

            if (Player != null && Mathf.Abs(Player.position.x - transform.position.x) <= 2.6f)
            {
                break;
            }
            if ((dir < 0f && transform.position.x <= minX + 0.3f) ||
                (dir > 0f && transform.position.x >= EffectiveMaxX - 0.3f))
            {
                break;
            }

            yield return new WaitForFixedUpdate();
        }

        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (animator != null) animator.SetBool(hashRun, false);

        if (!isAlive || isStaggered) yield break;

        LookAtPlayer();
        TriggerAnim(hashAnticipateAttack);
        yield return new WaitForSeconds(0.45f * GetPhaseTempoMultiplier());

        TriggerAnim(hashAttack);
        cameraFollow?.TriggerShake(0.20f, 0.22f);
        yield return new WaitForSeconds(0.55f * GetPhaseTempoMultiplier());
    }

    /// <summary>
    /// 할로우 나이트 False Knight 시그니처 분노 패턴:
    /// 중앙으로 점프한 뒤 좌우로 번갈아 철퇴를 쾅쾅 내려찍으며 천장에서 돌덩이를 떨어뜨린다.
    /// </summary>
    private IEnumerator PatternRageSlam()
    {
        float centerX = (minX + EffectiveMaxX) * 0.5f;

        // 1. 아레나 중앙으로 점프
        if (Mathf.Abs(transform.position.x - centerX) > 1.5f)
        {
            float dirToCenter = centerX >= transform.position.x ? 1f : -1f;
            transform.localScale = new Vector3(dirToCenter, 1f, 1f);
            TriggerAnim(hashAnticipateJump);
            yield return new WaitForSeconds(0.32f);

            yield return StartCoroutine(ExecuteParabolicJump(centerX, JumpForce * 0.95f, hashJump));
            TriggerAnim(hashLand);
            cameraFollow?.TriggerShake(0.16f, 0.16f);
            yield return new WaitForSeconds(0.18f);
        }

        // 2. 좌우 번갈아 쾅쾅 내려찍기 + 천장 돌덩이 낙하
        int slamCount = currentPhase >= 3 ? 8 : 6;
        float slamInterval = currentPhase >= 3 ? 0.34f : 0.42f;
        float facing = Random.value > 0.5f ? 1f : -1f;

        for (int i = 0; i < slamCount; i++)
        {
            if (!isAlive || isStaggered) yield break;

            transform.localScale = new Vector3(facing, 1f, 1f);
            TriggerAnim(hashRageSlam);

            yield return new WaitForSeconds(0.12f);
            if (!isAlive || isStaggered) yield break;

            cameraFollow?.TriggerShake(0.18f, 0.24f);
            SpawnCeilingRocks(currentPhase >= 3 ? 3 : 2);

            facing *= -1f;
            yield return new WaitForSeconds(Mathf.Max(0.12f, slamInterval - 0.12f));
        }

        yield return new WaitForSeconds(0.55f * GetPhaseTempoMultiplier());
    }

    private void SpawnCeilingRocks(int count)
    {
        if (fallingRockSprite == null) return;

        float leftBound = minX - 1.0f;
        float rightBound = EffectiveMaxX + 0.5f;

        for (int i = 0; i < count; i++)
        {
            float spawnX = Random.Range(leftBound, rightBound);
            float spawnY = rockSpawnHeight + Random.Range(0f, 1.2f);

            GameObject rockObj = new GameObject("FallingRock");
            rockObj.transform.position = new Vector3(spawnX, spawnY, 0f);

            FallingRock rock = rockObj.AddComponent<FallingRock>();
            rock.Initialize(fallingRockSprite, GroundMask, Random.Range(0.55f, 0.72f));
        }
    }

    /// <summary>
    /// 물리 엔진의 속도(linearVelocity)를 활용해 떨림 없는 자연스러운 포물선 점프 및 착지를 수행합니다.
    /// </summary>
    private IEnumerator ExecuteParabolicJump(float targetX, float verticalForce, int airborneTriggerHash)
    {
        if (rb == null) yield break;

        targetX = Mathf.Clamp(targetX, minX, EffectiveMaxX);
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
            if (!isAlive || isStaggered) yield break;

            airborneTimer += Time.fixedDeltaTime;

            // 맵 좌우 경계에 닿으면 벽 마찰에 끼이지 않도록 수평 속도만 0으로 제한
            if ((rb.position.x <= minX && rb.linearVelocity.x < 0f) ||
                (rb.position.x >= EffectiveMaxX && rb.linearVelocity.x > 0f))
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
        float clampedX = Mathf.Clamp(transform.position.x, minX, EffectiveMaxX);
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
        if (transform.position.x < minX || transform.position.x > EffectiveMaxX)
        {
            ClampPosition();
        }
    }

    #endregion
}
