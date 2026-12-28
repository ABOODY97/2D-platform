using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerAbilities : MonoBehaviour
{
    [Header("مهارة السرعة (زر Z)")]
    [SerializeField] private KeyCode speedKey = KeyCode.Z;
    [SerializeField] private float speedMultiplier = 1.65f;
    [SerializeField] private float speedBuffDuration = 4f;
    [SerializeField] private float speedCooldown = 20f;
    [SerializeField] private Color speedGlowColor = new Color(0.45f, 0.9f, 1f, 1f);

    [Header("واجهة مهارة السرعة (UI)")]
    [SerializeField] private Image speedCooldownOverlay; // صورة سوداء شفافة فوق أيقونة السرعة
    [SerializeField] private TMP_Text speedTimerText;    // نص التايمر (20..1) فوق أيقونة السرعة

    [Header("مهارة استعادة القلب (زر X)")]
    [SerializeField] private KeyCode healKey = KeyCode.X;
    [SerializeField] private float healAmount = 1f;
    [SerializeField] private float healCooldown = 20f;

    [Header("واجهة مهارة القلب (UI)")]
    [SerializeField] private GameObject healSkillUI;     // الكائن الكامل لأيقونة مهارة القلب (لإخفائه في الهاردكور)
    [SerializeField] private Image healCooldownOverlay;  // صورة سوداء شفافة فوق أيقونة القلب
    [SerializeField] private TMP_Text healTimerText;     // نص التايمر (20..1) فوق أيقونة القلب

    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private Rigidbody2D rb;
    private SpriteRenderer sr;

    private float speedCooldownTimer = 0f;
    private float healCooldownTimer = 0f;
    private bool isSpeedBoosted = false;
    private Color originalColor = Color.white;

    // قائمة لتعديل متغيرات السرعة في PlayerMovement تلقائياً وإعادتها لأصلها
    private readonly List<(FieldInfo field, float baseValue)> speedFields = new List<(FieldInfo, float)>();

    void Awake()
    {
        playerMovement = GetComponent<PlayerMovement>();
        playerHealth = GetComponent<PlayerHealth>();
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();

        if (sr != null)
            originalColor = sr.color;

        CacheSpeedFields();
    }

    void Start()
    {
        UpdateSkillUI(speedCooldownTimer, speedCooldown, speedCooldownOverlay, speedTimerText);
        UpdateSkillUI(healCooldownTimer, healCooldown, healCooldownOverlay, healTimerText);

        if (HardcoreMode.IsHardcoreActive)
        {
            HideHealSkillUI();
        }
    }

    void Update()
    {
        if (PauseMenu.IsPaused || LevelFinish.IsVictorySequenceActive) return;

        // تحديث عداد السرعة
        if (speedCooldownTimer > 0f)
        {
            speedCooldownTimer = Mathf.Max(0f, speedCooldownTimer - Time.deltaTime);
            UpdateSkillUI(speedCooldownTimer, speedCooldown, speedCooldownOverlay, speedTimerText);
        }

        // تحديث عداد القلب
        if (healCooldownTimer > 0f)
        {
            healCooldownTimer = Mathf.Max(0f, healCooldownTimer - Time.deltaTime);
            UpdateSkillUI(healCooldownTimer, healCooldown, healCooldownOverlay, healTimerText);
        }

        // تفعيل السرعة بضغطة Z
        if (Input.GetKeyDown(speedKey) && speedCooldownTimer <= 0f && !isSpeedBoosted)
        {
            StartCoroutine(ActivateSpeedBoost());
        }

        // تفعيل استعادة القلب بضغطة X
        if (Input.GetKeyDown(healKey) && healCooldownTimer <= 0f)
        {
            TryActivateHeal();
        }
    }

    void FixedUpdate()
    {
        // حل احتياطي إذا لم يكن في PlayerMovement متغير باسم Speed
        if (isSpeedBoosted && speedFields.Count == 0 && rb != null && Mathf.Abs(rb.linearVelocity.x) > 0.1f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x * speedMultiplier, rb.linearVelocity.y);
        }
    }

    private void HideHealSkillUI()
    {
        // 1. إخفاء الكائن الكامل للأيقونة إذا تم ربطه في Inspector
        if (healSkillUI != null)
        {
            healSkillUI.SetActive(false);
            return;
        }

        // 2. إخفاء تلقائي لأب طبقة التبريد بشرط ألا يكون الـ Canvas وألا يضم أيقونة السرعة Z
        if (healCooldownOverlay != null)
        {
            Transform parent = healCooldownOverlay.transform.parent;
            bool sharesParentWithSpeed = speedCooldownOverlay != null && parent != null && speedCooldownOverlay.transform.IsChildOf(parent);

            if (parent != null && parent.GetComponent<Canvas>() == null && !sharesParentWithSpeed)
            {
                parent.gameObject.SetActive(false);
                return;
            }

            healCooldownOverlay.gameObject.SetActive(false);
        }

        if (healTimerText != null)
            healTimerText.gameObject.SetActive(false);
    }

    private void CacheSpeedFields()
    {
        if (playerMovement == null) return;

        FieldInfo[] fields = playerMovement.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (FieldInfo f in fields)
        {
            if (f.FieldType != typeof(float)) continue;
            string lowerName = f.Name.ToLower();

            if (lowerName.Contains("speed") && !lowerName.Contains("jump") && !lowerName.Contains("fall"))
            {
                float val = (float)f.GetValue(playerMovement);
                if (val > 0f)
                {
                    speedFields.Add((f, val));
                }
            }
        }
    }

    private IEnumerator ActivateSpeedBoost()
    {
        isSpeedBoosted = true;
        speedCooldownTimer = speedCooldown;
        UpdateSkillUI(speedCooldownTimer, speedCooldown, speedCooldownOverlay, speedTimerText);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayTeleport();

        if (sr != null)
            sr.color = speedGlowColor;

        // مضاعفة السرعة
        foreach (var item in speedFields)
            item.field.SetValue(playerMovement, item.baseValue * speedMultiplier);

        yield return new WaitForSeconds(speedBuffDuration);

        // إعادة السرعة الطبيعية
        foreach (var item in speedFields)
            item.field.SetValue(playerMovement, item.baseValue);

        if (sr != null)
            sr.color = originalColor;

        isSpeedBoosted = false;
    }

    private void TryActivateHeal()
    {
        if (HardcoreMode.IsHardcoreActive) return;
        if (playerHealth == null) return;

        // دالة Heal تعيد true فقط إذا كانت القلوب ناقصة وتمت الزيادة فعلاً
        bool healed = playerHealth.Heal(healAmount);
        if (healed)
        {
            healCooldownTimer = healCooldown;
            UpdateSkillUI(healCooldownTimer, healCooldown, healCooldownOverlay, healTimerText);
        }
    }

    private void UpdateSkillUI(float currentTimer, float maxCooldown, Image overlay, TMP_Text timerText)
    {
        bool isOnCooldown = currentTimer > 0f;

        if (overlay != null)
        {
            overlay.fillAmount = isOnCooldown ? (currentTimer / maxCooldown) : 0f;
        }

        if (timerText != null)
        {
            timerText.gameObject.SetActive(isOnCooldown);
            if (isOnCooldown)
            {
                timerText.text = Mathf.CeilToInt(currentTimer).ToString();
            }
        }
    }
}
