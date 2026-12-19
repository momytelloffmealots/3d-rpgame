using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AudioSettingsTabs
{
    private static readonly (AudioCategory category, string label)[] Options =
    {
        (AudioCategory.MenuMusic, "Nhạc menu"),
        (AudioCategory.GameMusic, "Nhạc trong game"),
        (AudioCategory.Weapons, "Bắn và nạp đạn"),
        (AudioCategory.WeaponSwitch, "Đổi vũ khí"),
        (AudioCategory.BulletImpacts, "Đạn trúng bề mặt"),
        (AudioCategory.Casings, "Vỏ đạn rơi"),
        (AudioCategory.Movement, "Bước chân và di chuyển"),
        (AudioCategory.Player, "Nhân vật và nhịp tim"),
        (AudioCategory.Explosions, "Tiếng nổ"),
        (AudioCategory.Environment, "Môi trường và cửa"),
        (AudioCategory.Television, "TV và giải đố"),
        (AudioCategory.Interface, "Giao diện và kết quả")
    };

    private readonly AudioManager audio;
    private readonly RectTransform card;
    private readonly RectTransform basicBgm;
    private readonly RectTransform basicSfx;
    private readonly GameObject advancedPanel;
    private readonly TMP_Text basicLabel;
    private readonly TMP_Text advancedLabel;
    private readonly List<(AudioCategory category, Slider slider, Toggle toggle, TMP_Text value)> rows = new();

    public AudioSettingsTabs(AudioManager audio, Slider bgmSlider, Slider sfxSlider)
    {
        this.audio = audio;
        basicBgm = (RectTransform)bgmSlider.transform.parent;
        basicSfx = (RectTransform)sfxSlider.transform.parent;
        card = (RectTransform)basicSfx.parent;
        var subtitle = card.Find("SettingsSub");
        if (subtitle != null) subtitle.gameObject.SetActive(false);
        var template = card.Find("Btn_Back").GetComponent<Button>();
        basicLabel = CreateTab(template, "BasicTab", "CƠ BẢN", -125f, false);
        advancedLabel = CreateTab(template, "AdvancedTab", "NÂNG CAO", 125f, true);

        advancedPanel = new GameObject("AdvancedAudio", typeof(RectTransform));
        var panel = (RectTransform)advancedPanel.transform;
        panel.SetParent(card, false);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        for (int index = 0; index < Options.Length; index++)
            AddRow(panel, index);

        SelectTab(false);
    }

    private TMP_Text CreateTab(Button template, string name, string title, float x, bool advanced)
    {
        var button = Object.Instantiate(template, card);
        button.name = name;
        var rect = (RectTransform)button.transform;
        Place(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), x, -83f, 230f, 40f);
        var label = button.GetComponentInChildren<TMP_Text>();
        label.text = title;
        label.fontSize = 17f;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() => SelectTab(advanced));
        return label;
    }

    private void AddRow(RectTransform panel, int index)
    {
        var (category, label) = Options[index];
        var row = Object.Instantiate(basicSfx, panel);
        row.name = category.ToString();
        Place(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), 0f, -137f - index * 41f, 540f, 37f);

        var title = row.Find("Title").GetComponent<TMP_Text>();
        title.text = label;
        title.fontSize = 15f;
        Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), 12f, 0f, 182f, 30f);

        var slider = row.GetComponentInChildren<Slider>();
        Place((RectTransform)slider.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), 195f, 0f, 177f, 25f);
        if (slider.handleRect != null)
            slider.handleRect.sizeDelta = new Vector2(14f, -7f);
        slider.minValue = 0f;
        slider.onValueChanged = new Slider.SliderEvent();
        slider.onValueChanged.AddListener(value => audio.SetCategoryVolume(category, value));

        var valueText = row.Find("ValueText").GetComponent<TMP_Text>();
        valueText.fontSize = 15f;
        Place(valueText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), 375f, 0f, 49f, 30f);

        var toggle = row.GetComponentInChildren<Toggle>();
        Place((RectTransform)toggle.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), -9f, 0f, 96f, 30f);
        toggle.onValueChanged = new Toggle.ToggleEvent();
        toggle.onValueChanged.AddListener(muted => audio.SetCategoryMuted(category, muted));
        rows.Add((category, slider, toggle, valueText));
    }

    public void SelectTab(bool advanced)
    {
        basicBgm.gameObject.SetActive(!advanced);
        basicSfx.gameObject.SetActive(!advanced);
        advancedPanel.SetActive(advanced);
        var size = card.sizeDelta;
        size.y = advanced ? 229f + Options.Length * 41f : 482f;
        card.sizeDelta = size;
        basicBgm.anchoredPosition = new Vector2(0f, -137f);
        basicSfx.anchoredPosition = new Vector2(0f, -247f);
        UpdateTabColor(basicLabel, !advanced);
        UpdateTabColor(advancedLabel, advanced);
        Refresh();
    }

    public void Refresh()
    {
        foreach (var (category, slider, toggle, valueText) in rows)
        {
            float volume = audio.GetCategoryVolume(category);
            bool muted = audio.IsCategoryMuted(category);
            float displayedVolume = muted ? 0f : volume;
            slider.SetValueWithoutNotify(displayedVolume);
            toggle.SetIsOnWithoutNotify(muted);
            valueText.text = $"{Mathf.RoundToInt(displayedVolume * 100f)}%";
        }
    }

    private static void UpdateTabColor(TMP_Text label, bool selected)
    {
        var image = label.GetComponentInParent<Button>().targetGraphic;
        image.color = selected ? new Color(0.22f, 0.75f, 0.9f) : new Color(0.13f, 0.2f, 0.27f);
        label.color = selected ? new Color(0.04f, 0.09f, 0.13f) : new Color(0.86f, 0.92f, 0.96f);
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
