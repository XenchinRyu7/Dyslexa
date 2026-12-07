using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.IO;
using System.Collections.Generic;
using System;

/// <summary>
/// Controller untuk Settings Window di HomeScreen yang sekarang difungsikan sebagai
/// Dashboard Pemantauan & Manajemen Data Sesi Bermain Anak.
/// 
/// Setup di Unity Inspector:
///   - settingsWindow     : GameObject panel/window
///   - btnSettings        : Tombol buka settings
///   - btnExcel           : Export Excel
///   - btnPdf             : Export HTML/PDF
///   - btnClose           : Tutup window
///   - monitoringContent  : Transform / RectTransform Conctent dari Scroll View yang ada di Editor
/// </summary>
public class SettingsWindowManager : MonoBehaviour
{
    [Header("Window Panel")]
    public GameObject settingsWindow;

    [Header("Buttons")]
    public Button btnSettings;
    public Button btnExcel;
    public Button btnPdf;
    public Button btnClose;

    [Header("Monitoring Dashboard")]
    public Transform monitoringContent;

    // AdaptiveMode secara permanen ML (1), properties dihilangkan untuk UI,
    // tetapi kita masih menyediakan properti ini jika dibutuhkan backward compat
    public static bool UseML => true;

    void Start()
    {
        if (settingsWindow != null)
            settingsWindow.SetActive(false);

        // Button listeners
        if (btnSettings != null) btnSettings.onClick.AddListener(OpenSettingsWindow);
        if (btnExcel    != null) btnExcel.onClick.AddListener(OnExportExcelClicked);
        if (btnPdf      != null) btnPdf.onClick.AddListener(OnExportPdfClicked);
        if (btnClose    != null) btnClose.onClick.AddListener(CloseSettingsWindow);
    }

    // ── Window Visibility ─────────────────────────────────────────

    public void OpenSettingsWindow()
    {
        if (settingsWindow != null)
        {
            settingsWindow.SetActive(true);
            Debug.Log("[Settings] Window dibuka.");
            CreateOrUpdateMonitoringUI();
        }
    }

    public void CloseSettingsWindow()
    {
        if (settingsWindow != null)
        {
            settingsWindow.SetActive(false);
            Debug.Log("[Settings] Window ditutup.");
        }
    }

    // ── Dynamic Monitoring UI ──────────────────────────────────────

    private void CreateOrUpdateMonitoringUI()
    {
        if (monitoringContent == null)
        {
            Debug.LogError("[Settings] monitoringContent belum di-assign di Inspector!");
            return;
        }

        // 1. Bersihkan UI lama
        foreach (Transform child in monitoringContent)
        {
            Destroy(child.gameObject);
        }

        // 2. Baca daftar semua profil anak
        List<PlayerProfile> profiles = PlayerProfileManager.Instance != null 
            ? PlayerProfileManager.Instance.GetAllProfiles() 
            : new List<PlayerProfile>();

        Debug.Log($"[Settings] Jumlah profil ditemukan: {profiles.Count}");

        // 3. Baca data session_logs untuk hitung waktu respons rata-rata
        string sessionLogPath = Path.Combine(Application.persistentDataPath, "session_logs.json");
        List<SessionLog> allSessions = new List<SessionLog>();
        if (File.Exists(sessionLogPath))
        {
            try
            {
                string json = File.ReadAllText(sessionLogPath);
                SessionLogList logs = JsonUtility.FromJson<SessionLogList>(json);
                if (logs != null && logs.sessions != null)
                {
                    allSessions = logs.sessions;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Settings] Gagal memuat session logs untuk monitoring: {e.Message}");
            }
        }

        // 4. Render Kartu Anak
        if (profiles.Count == 0)
        {
            GameObject emptyRow = new GameObject("EmptyCard", typeof(RectTransform));
            emptyRow.transform.SetParent(monitoringContent, false);
            RectTransform ert = emptyRow.GetComponent<RectTransform>();
            ert.sizeDelta = new Vector2(0, 50);

            CreateTextObject(emptyRow.transform, "Belum ada profil anak yang terdaftar.", 14, Color.white, FontStyles.Italic);
        }
        else
        {
            foreach (var profile in profiles)
            {
                try
                {
                    CreateCard(monitoringContent, profile, allSessions);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[Settings] Gagal merender kartu untuk {profile.playerName}: {ex.Message}\n{ex.StackTrace}");
                }
            }
        }
    }

    private TMP_FontAsset GetValidTMPFont()
    {
        if (settingsWindow != null)
        {
            TextMeshProUGUI[] existingTexts = settingsWindow.GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var t in existingTexts)
            {
                if (t != null && t.font != null)
                    return t.font;
            }
        }
        return null;
    }

    private void CreateCard(Transform parent, PlayerProfile profile, List<SessionLog> allSessions)
    {
        // 1. Load progress anak
        int diffVisual = 1;
        int diffFono = 1;
        int nodeVisual = 0;
        int nodeFono = 0;
        int totalSessions = 0;
        float overallAcc = 0f;

        string progressPath = Path.Combine(Application.persistentDataPath, $"progress_{profile.profileId}.json");
        if (File.Exists(progressPath))
        {
            try
            {
                string json = File.ReadAllText(progressPath);
                GameProgress prog = JsonUtility.FromJson<GameProgress>(json);
                if (prog != null)
                {
                    diffVisual = prog.difficultyVisual;
                    diffFono = prog.difficultyFonologis;
                    nodeVisual = prog.unlockedNodeVisual;
                    nodeFono = prog.unlockedNodeFonologis;
                    totalSessions = prog.totalSessionsCompleted;
                    overallAcc = prog.overallAccuracy;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Settings] Gagal memuat progress untuk {profile.playerName}: {e.Message}");
            }
        }

        // 2. Hitung rata-rata waktu respons dari session_logs
        List<SessionLog> playerSessions = allSessions.FindAll(s => s != null && s.profileId != null && s.profileId == profile.profileId);
        float avgResponseTime = 0f;
        if (playerSessions.Count > 0)
        {
            float sum = 0f;
            foreach (var s in playerSessions)
            {
                sum += s.avg_response_time;
            }
            avgResponseTime = sum / playerSessions.Count;
        }

        // 3. Buat Game Object Card
        GameObject card = new GameObject("PlayerCard", typeof(RectTransform));
        card.transform.SetParent(parent, false);
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(0, 240); // Tinggi kartu diperbesar agar tulisan raksasa muat

        Image cardBg = card.AddComponent<Image>();
        cardBg.color = new Color(0.18f, 0.22f, 0.3f, 0.95f); // Warna kartu semi-transparan

        // Tambah HorizontalLayoutGroup untuk membagi 2 kolom (kiri-kanan)
        HorizontalLayoutGroup hlg = card.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 40f; // Jarak antar kolom lebih lebar
        hlg.childForceExpandHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childControlHeight = true;
        hlg.childControlWidth = true;
        hlg.padding = new RectOffset(30, 30, 20, 20);

        // ── KOLOM 1 (KIRI): IDENTITAS ANAK ─────────────────────────
        GameObject col1 = new GameObject("Col_Identity", typeof(RectTransform));
        col1.transform.SetParent(card.transform, false);
        col1.AddComponent<LayoutElement>().flexibleWidth = 1.0f;
        
        VerticalLayoutGroup vlg1 = col1.AddComponent<VerticalLayoutGroup>();
        vlg1.spacing = 10f; // Spacing diperbesar
        vlg1.childForceExpandHeight = false;
        vlg1.childForceExpandWidth = true;
        vlg1.childControlWidth = true;
        vlg1.childControlHeight = true;

        // Nama Anak (Raksasa, Bold)
        CreateTextObject(col1.transform, profile.playerName, 38, Color.white, FontStyles.Bold);
        
        // Detail (Usia, Gender)
        string detailStr = $"Usia: {profile.age} Tahun  |  {profile.gender}";
        CreateTextObject(col1.transform, detailStr, 26, new Color(0.7f, 0.75f, 0.8f, 1f));
        
        // Tanggal Terdaftar
        string dateStr = profile.creationDate.Length >= 10 ? profile.creationDate.Substring(0, 10) : profile.creationDate;
        CreateTextObject(col1.transform, $"Terdaftar: {dateStr}", 22, new Color(0.55f, 0.6f, 0.65f, 1f));

        // ── KOLOM 2 (KANAN): ADAPTASI DDA & PERFORMA ───────────────
        GameObject col2 = new GameObject("Col_Stats", typeof(RectTransform));
        col2.transform.SetParent(card.transform, false);
        col2.AddComponent<LayoutElement>().flexibleWidth = 1.6f; // Kasih porsi lebih lebar untuk stats

        VerticalLayoutGroup vlg2 = col2.AddComponent<VerticalLayoutGroup>();
        vlg2.spacing = 8f; // Spacing diperbesar
        vlg2.childForceExpandHeight = false;
        vlg2.childForceExpandWidth = true;
        vlg2.childControlWidth = true;
        vlg2.childControlHeight = true;

        // Sub-bagian 1: DDA
        CreateTextObject(col2.transform, "STATUS ADAPTASI (DDA)", 26, new Color(0.14f, 0.45f, 1f, 1f), FontStyles.Bold);
        
        string visualStatus = $"🎨 Visual: Diff {diffVisual} (Lvl {nodeVisual + 1})";
        CreateTextObject(col2.transform, visualStatus, 24, Color.white);

        string fonoStatus = $"🔊 Fonologis: Diff {diffFono} (Lvl {nodeFono + 1})";
        CreateTextObject(col2.transform, fonoStatus, 24, Color.white);

        // Spacer pemisah tipis
        CreateTextObject(col2.transform, "", 10, Color.clear);

        // Sub-bagian 2: Performa
        CreateTextObject(col2.transform, "PERFORMA RATA-RATA", 26, new Color(0f, 0.85f, 0.5f, 1f), FontStyles.Bold);

        string accPct = $"{Mathf.RoundToInt(overallAcc * 100f)}%";
        string timeStr = avgResponseTime > 0 ? $"{avgResponseTime:F1}s" : "-";
        string perfStr = $"Akurasi: {accPct}  |  Waktu Jawab: {timeStr}  |  {totalSessions} Sesi";
        CreateTextObject(col2.transform, perfStr, 24, Color.white);
    }

    private TextMeshProUGUI CreateTextObject(Transform parent, string content, int fontSize, Color color, FontStyles fontStyle = FontStyles.Normal)
    {
        GameObject go = new GameObject("TxtInfo", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(200, fontSize + 8); // Set default size agar tidak 0x0

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        
        TMP_FontAsset existingFont = GetValidTMPFont();
        if (existingFont != null)
        {
            text.font = existingFont;
        }

        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.fontStyle = fontStyle;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.alignment = TextAlignmentOptions.Left;

        return text;
    }

    // ── Export Actions ────────────────────────────────────────────

    private void OnExportExcelClicked()
    {
        Debug.Log("[Settings] Export ke Excel...");
        if (DataExportManager.Instance != null)
            DataExportManager.Instance.ExportToCSV();
        else
        {
            PlayerProfileManager.Instance?.ExportToCSV();
            Debug.LogWarning("[Settings] DataExportManager tidak ditemukan, menggunakan fallback.");
        }
    }

    private void OnExportPdfClicked()
    {
        Debug.Log("[Settings] Export ke PDF/HTML Report...");
        if (DataExportManager.Instance != null)
            DataExportManager.Instance.ExportToPDF();
        else
            Debug.LogError("[Settings] DataExportManager tidak ditemukan!");
    }
}
