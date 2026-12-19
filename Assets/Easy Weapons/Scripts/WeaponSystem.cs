// Easy Weapons by MutantGopher
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

public class WeaponSystem : MonoBehaviour
{
    public GameObject[] weapons = new GameObject[0];
    public int startingWeaponIndex = 0;

    private static readonly string[] WeaponButtons =
    {
        "Weapon 1", "Weapon 2", "Weapon 3", "Weapon 4", "Weapon 5",
        "Weapon 6", "Weapon 7", "Weapon 8", "Weapon 9"
    };
    private int weaponIndex;
    private bool hasSelectedWeapon;
    private EventInstance equipSound;
    private AudioManager audioManager;
    private const string EquipEventPath = "event:/GunSound/Equip";

    public int ActiveWeaponIndex => weaponIndex;
    public GameObject ActiveWeapon => (weaponIndex >= 0 && weaponIndex < weapons.Length) ? weapons[weaponIndex] : null;

    private void Start() => SetActiveWeapon(startingWeaponIndex);

    private void Update()
    {
        if (!GameFlowManager.IsPlaying) return;

        for (int i = 0; i < weapons.Length && i < WeaponButtons.Length; i++)
        {
            if (Input.GetButtonDown(WeaponButtons[i])) SetActiveWeapon(i);
        }

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll > 0f) NextWeapon();
        else if (scroll < 0f) PreviousWeapon();
    }

    public void SetActiveWeapon(int index)
    {
        if (index < 0 || index >= weapons.Length || weapons[index] == null) return;

        bool changedWeapon = hasSelectedWeapon && ActiveWeapon != weapons[index];
        SendMessageUpwards("OnEasyWeaponsSwitch", SendMessageOptions.DontRequireReceiver);
        weaponIndex = index;
        hasSelectedWeapon = true;
        foreach (var weapon in weapons)
        {
            if (weapon != null) weapon.SetActive(weapon == weapons[index]);
        }

        // Chỉ kích hoạt tiếng đổi súng khi thực sự đổi khẩu và đang ở trạng thái chơi.
        if (changedWeapon && GameFlowManager.IsPlaying) PlayEquipSound();
    }

    private void PlayEquipSound()
    {
        float gain = AudioManager.CategoryGain(AudioCategory.WeaponSwitch);
        if (gain <= 0f || (AudioManager.Instance != null && AudioManager.Instance.IsSfxMuted)) return;

        if (!equipSound.isValid())
        {
            if (RuntimeManager.StudioSystem.getEvent(EquipEventPath, out var description) != FMOD.RESULT.OK)
                return;
            if (description.createInstance(out equipSound) != FMOD.RESULT.OK) return;
            audioManager = AudioManager.Instance;
            if (audioManager != null) audioManager.OnVolumeChanged += ApplyEquipVolume;
        }

        equipSound.set3DAttributes(RuntimeUtils.To3DAttributes(gameObject));
        // Dùng lại event đổi súng và áp dụng mức WeaponSwitch hiện tại trước khi phát.
        equipSound.setVolume(gain);
        // FMOD phát event đổi súng đã đặt âm lượng của nhóm WeaponSwitch.
        equipSound.start();
    }

    private void ApplyEquipVolume()
    {
        if (equipSound.isValid()) equipSound.setVolume(AudioManager.CategoryGain(AudioCategory.WeaponSwitch));
    }

    private void OnDestroy()
    {
        if (audioManager != null) audioManager.OnVolumeChanged -= ApplyEquipVolume;
        if (!equipSound.isValid()) return;
        equipSound.stop(STOP_MODE.IMMEDIATE);
        equipSound.release();
    }

    public void NextWeapon() => CycleWeapon(1);
    public void PreviousWeapon() => CycleWeapon(-1);

    private void CycleWeapon(int direction)
    {
        int index = weaponIndex;
        for (int i = 0; i < weapons.Length; i++)
        {
            index = (index + direction + weapons.Length) % weapons.Length;
            if (weapons[index] == null) continue;
            SetActiveWeapon(index);
            return;
        }
    }
}
