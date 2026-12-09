// Easy Weapons by MutantGopher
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

        SendMessageUpwards("OnEasyWeaponsSwitch", SendMessageOptions.DontRequireReceiver);
        weaponIndex = index;
        foreach (var weapon in weapons)
        {
            if (weapon != null) weapon.SetActive(weapon == weapons[index]);
        }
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
