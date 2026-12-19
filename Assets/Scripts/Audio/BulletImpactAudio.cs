using System;
using System.Collections.Generic;
using UnityEngine;

public static class BulletImpactAudio
{
    private const float ImpactVolumeBoost = 1.5f;

    private enum Surface { Stone, Wood, Metal, Dirt, Water }

    private static readonly Dictionary<Surface, AudioClip> Clips = new();

    public static void Play(Collider collider, Vector3 point)
    {
        float volume = AudioManager.UnitySfxGain(AudioCategory.BulletImpacts);
        if (volume <= 0f) return;

        Surface surface = ResolveSurface(collider);
        if (!Clips.TryGetValue(surface, out AudioClip clip) || clip == null)
        {
            clip = Resources.Load<AudioClip>($"BulletImpacts/{surface}");
            if (clip == null) return;
            Clips[surface] = clip;
        }

        var emitter = new GameObject("Bullet impact");
        emitter.transform.position = point;
        var source = emitter.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.minDistance = 3f;
        source.maxDistance = 40f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.volume = volume * ImpactVolumeBoost * (surface switch
        {
            Surface.Metal => 0.44f,
            Surface.Dirt => 0.40f,
            Surface.Water => 0.48f,
            _ => 0.65f
        });
        source.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
        source.clip = clip;
        source.Play();
        UnityEngine.Object.Destroy(emitter, clip.length / source.pitch + 0.1f);
    }

    private static Surface ResolveSurface(Collider collider)
    {
        if (collider.sharedMaterial != null && Classify(collider.sharedMaterial.name) is Surface physicsSurface)
            return physicsSurface;

        for (Transform part = collider.transform; part != null; part = part.parent)
        {
            if (part.CompareTag("water")) return Surface.Water;
            if (Classify(part.tag) is Surface taggedSurface) return taggedSurface;
        }

        for (Transform part = collider.transform; part != null; part = part.parent)
        {
            var renderer = part.GetComponent<Renderer>();
            if (renderer != null && renderer.sharedMaterial != null &&
                Classify(renderer.sharedMaterial.name) is Surface renderedSurface)
                return renderedSurface;

            if (Classify(part.name) is Surface namedSurface) return namedSurface;
        }

        return collider is TerrainCollider ? Surface.Dirt : Surface.Stone;
    }

    private static Surface? Classify(string name)
    {
        if (Contains(name, "wood")) return Surface.Wood;
        if (Contains(name, "metal") || Contains(name, "steel") || Contains(name, "iron") ||
            Contains(name, "rolling door") || Contains(name, "_gate")) return Surface.Metal;
        if (Contains(name, "dirt") || Contains(name, "soil") || Contains(name, "grass") ||
            name.Equals("Ground", StringComparison.OrdinalIgnoreCase)) return Surface.Dirt;
        if (Contains(name, "stone") || Contains(name, "concrete") || Contains(name, "brick"))
            return Surface.Stone;
        return null;
    }

    private static bool Contains(string name, string word)
    {
        return name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
