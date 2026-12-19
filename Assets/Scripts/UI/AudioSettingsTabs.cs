using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AudioSettingsTabs : MonoBehaviour
{
    // Mỗi phần tử Rows trên SettingsCard nối một dòng Nâng cao với nhóm AudioCategory, slider, nút mute và ô phần trăm.
    [Serializable]
    private sealed class CategoryRow
    {
        public AudioCategory category;
        public Slider slider;
        public Toggle muteToggle;
        public TMP_Text valueText;
    }

    [Header("Scene References")]
    [SerializeField] private RectTransform card;
    [SerializeField] private GameObject basicPanel;
    [SerializeField] private GameObject advancedPanel;
    [SerializeField] private Button basicTab;
    [SerializeField] private Button advancedTab;
    [SerializeField] private TMP_Text basicLabel;
    [SerializeField] private TMP_Text advancedLabel;
    [SerializeField] private CategoryRow[] rows = Array.Empty<CategoryRow>();

    [Header("Tab Appearance")]
    [SerializeField] private float basicHeight = 482f;
    [SerializeField] private float advancedHeight = 721f;
    [SerializeField] private Color selectedBackground = new(0.22f, 0.75f, 0.9f);
    [SerializeField] private Color unselectedBackground = new(0.13f, 0.2f, 0.27f);
    [SerializeField] private Color selectedText = new(0.04f, 0.09f, 0.13f);
    [SerializeField] private Color unselectedText = new(0.86f, 0.92f, 0.96f);

    private AudioManager audio;

    private void Awake()
    {
        // Các dòng đã nằm trong scene. Chỉ nối điều khiển với nhóm âm lượng tương ứng.
        foreach (var row in rows)
        {
            // Khi kéo slider, Awake đã nối sự kiện On Value Changed tới SetCategoryVolume của đúng nhóm.
            row.slider.onValueChanged.AddListener(value => audio.SetCategoryVolume(row.category, value));
            // Khi bấm mute, SetCategoryMuted chỉ đổi trạng thái tắt tiếng để còn khôi phục được mức đã lưu.
            row.muteToggle.onValueChanged.AddListener(muted => audio.SetCategoryMuted(row.category, muted));
        }
    }

    private void OnEnable()
    {
        // Lấy AudioManager khi mở Cài đặt để đọc mức đã lưu và dùng chung một nguồn dữ liệu với game.
        audio = AudioManager.GetOrCreate();
        // Sau khi AudioManager áp dụng mức mới, nó báo sự kiện này để Refresh cập nhật giao diện.
        audio.OnVolumeChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        // Khi đóng Cài đặt, ngừng nhận sự kiện. Mở lại sẽ đăng ký và đọc mức hiện tại trong OnEnable.
        if (audio != null) audio.OnVolumeChanged -= Refresh;
    }

    // Trong scene, BasicTab → Button → On Click gọi ShowBasicTab.
    public void ShowBasicTab() => SelectTab(false);
    // Trong scene, AdvancedTab → Button → On Click gọi ShowAdvancedTab.
    public void ShowAdvancedTab() => SelectTab(true);

    // Đổi panel đang hiện, chiều cao thẻ và màu nút để báo tab được chọn.
    private void SelectTab(bool advanced)
    {
        basicPanel.SetActive(!advanced);
        advancedPanel.SetActive(advanced);
        card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, advanced ? advancedHeight : basicHeight);
        UpdateTabColor(basicTab, basicLabel, !advanced);
        UpdateTabColor(advancedTab, advancedLabel, advanced);
    }

    // Đọc lại âm lượng và mute từng nhóm từ AudioManager, rồi hiển thị mức phần trăm.
    private void Refresh()
    {
        foreach (var row in rows)
        {
            bool muted = audio.IsCategoryMuted(row.category);
            float displayedVolume = muted ? 0f : audio.GetCategoryVolume(row.category);
            // Cập nhật giao diện mà không gọi lại listener ghi cài đặt.
            row.slider.SetValueWithoutNotify(displayedVolume);
            row.muteToggle.SetIsOnWithoutNotify(muted);
            row.valueText.text = $"{Mathf.RoundToInt(displayedVolume * 100f)}%";
        }
    }

    private void UpdateTabColor(Button button, TMP_Text label, bool selected)
    {
        button.targetGraphic.color = selected ? selectedBackground : unselectedBackground;
        label.color = selected ? selectedText : unselectedText;
    }
}
