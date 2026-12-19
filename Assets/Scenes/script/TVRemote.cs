using FMODUnity;
using UnityEngine;

public class TVRemote : MonoBehaviour
{
    public float interactDistance = 10f;
    public EventReference clickSoundEvent;

    private enum Command { Channel, Power, VolumeUp, VolumeDown }

    private void Update()
    {
        if (!GameFlowManager.IsPlaying) return;

        if (Input.GetKeyDown(KeyCode.F)) UseRemote(Command.Channel);
        if (Input.GetKeyDown(KeyCode.X)) UseRemote(Command.Power);
        if (Input.GetKeyDown(KeyCode.Period)) UseRemote(Command.VolumeUp);
        if (Input.GetKeyDown(KeyCode.Comma)) UseRemote(Command.VolumeDown);
    }

    private void UseRemote(Command command)
    {
        // Phát tiếng bấm tại remote trước khi dò mục tiêu, nên bấm trượt vẫn nghe tiếng nút.
        AudioManager.PlayFmod(clickSoundEvent, AudioCategory.Television, gameObject);
        var camera = Camera.main;
        if (camera == null) return;

        var aim = camera.transform;
        if (!Physics.Raycast(aim.position, aim.forward, out var hit, interactDistance)) return;
        var tv = hit.collider.GetComponentInParent<TVController>();
        if (tv == null)
        {
            if (command == Command.Power) hit.collider.GetComponentInParent<RollingDoor>()?.ToggleDoor();
            return;
        }

        switch (command)
        {
            case Command.Channel: tv.NextChannel(); break;
            case Command.Power: tv.TogglePower(); break;
            case Command.VolumeUp: tv.ChangeVolume(0.1f); break;
            case Command.VolumeDown: tv.ChangeVolume(-0.1f); break;
        }
    }
}
