using System.Collections;
using System.Collections.Generic;
using UnityEngine;
//using UnityEngine.Events;

namespace Sydewa
{
    [ExecuteAlways]
    public class LightingManager : MonoBehaviour
    {
        #region Parameters
        //Scene References
        [SerializeField] private Light SunDirectionalLight;
        [SerializeField] private LightingPreset Preset;

        //Rotation axis
        public enum RotationAxis { X, Y }
        [SerializeField] private RotationAxis rotationAxis = RotationAxis.X;

        [Space(10)]
        //Everything needed for the day cycle
        //morningInterval and afterNoonInterval is from where you consider morning and the after noon starts and ends. Only values from 0 to 1 (to calculate: TimeOfDayYouWant/24 )
        [Header("Day Cycle Parameters")]
        public bool IsDayCycleOn = true;
        public bool RandomStartTime;
        [Range(0, 24)] public float TimeOfDay = 12f;
        [Range(0, 24)] public float StartTime = 12f;
        //How long the day cycle will be in seconds
        [Range(1, 600)] public float CycleDuration = 360f;
        public Vector2 morningInterval = new Vector2(0f, 0.5f);
        public Vector2 afterNoonInterval = new Vector2(0.5f, 1f);
        public Vector2 lightIntensity = new Vector2(0f, 1f);
        private float intensity;

        [Space(10)]

        [Header("Shadows Parameters")]
        public bool IsShadowChangeOn;
        [Range(0f, 1f)] public float shadowStrength = 0.5f;
        private float _shadowStrength;

        [Space(10)]

        //You can delete everything that uses this parameters if you don't have a custom skybox that you want to edit with this script or just uncheck the IsSkyBoxOn in the inspector and you'll be fine
        [Header("Skybox Parameters")]
        public bool IsSkyBoxOn;
        public Material skyboxMat;
        public string customPropertyName;
        private float skyboxParam;

        [Space(10)]

        [Header("Moon Parameters")]
        public bool IsMoonActive;
        public Light MoonDirectionalLight;
        public bool IsMoonRotationOn;
        public Vector2 MoonIntensity = new Vector2(0f, 1f);
        [Range(0f, 1f)] public float MoonShadowStrength = 0.5f;

        [Space(10)]
        [Header("Events")]
        //Enable or disable the events
        public bool IsEventsOn;
        //Create events
        public List<EventInfo> events;
        //The events won't happen EXACTLY at the time you want, but it will be as close as possible. To make the script invoke the event you'll need to have this tolerance. I recommend values from 0.2 and 0.05
        //but you can experiment and try it yourself. This is only to prevent the script skiping the event because it didn't exactly get to 6pm or whatever the time of the event was. 
        [SerializeField] private float eventsTolerance = 0.2f;
        [SerializeField][Range(0f, 24f)] private float ResetEventsTime = 0.1f;
        private bool DayCycleCompleted;

        // --- THÊM BIẾN CHO FMOD ---
        [Space(10)]
        [Header("FMOD Audio")]
        public FMODUnity.EventReference dayNightBGMEvent; // Gắn Event nhạc nền vào đây
        private FMOD.Studio.EventInstance bgmInstance; // Quản lý vòng đời của âm thanh
                                                       // --------------------------

        #endregion

        private void Start()
        {
            if (IsDayCycleOn)
            {
                if (RandomStartTime)
                {
                    TimeOfDay = Random.Range(0f, 24f);
                    Debug.Log("Random Start Time: " + TimeOfDay);
                }
                else if (!RandomStartTime)
                {
                    TimeOfDay = StartTime;
                    TimeOfDay %= 24;
                }
            }

            if (IsEventsOn)
            {
                ResetEvents();
            }

        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                //(Replace with a reference to your game time if needed)
                if (Preset != null && IsDayCycleOn)
                {
                    TimeOfDay += (Time.deltaTime / CycleDuration) * 24f;
                    TimeOfDay %= 24; //Modulus to ensure always between 0-24
                }

                // Trong Play Mode, luồng này khởi động event nhạc hoặc cập nhật giờ cho event đang phát.
                UpdateDayNightMusic();
            }

            if (Preset == null)
                return;

            UpdateLighting(TimeOfDay / 24f);
            if (Application.isPlaying && IsMoonActive && MoonDirectionalLight != null)
            {
                UpdateMoonLighting(TimeOfDay / 24f);
            }


            //Detects when an event should trigger
            if (IsEventsOn)
            {
                foreach (var eventInfo in events)
                {
                    float timeDifference = Mathf.Abs(eventInfo.Time - TimeOfDay);
                    if (timeDifference <= eventsTolerance && !eventInfo.executed)
                    {
                        eventInfo.executed = true;
                        eventInfo.Event.Invoke();
                        Debug.Log("Event: " + eventInfo.eventName);
                    }
                }

                if (!DayCycleCompleted && TimeOfDay < ResetEventsTime)
                {
                    DayCycleCompleted = true;
                    ResetEvents();

                    Debug.Log("Day completed + reset");
                }
                else if (TimeOfDay > ResetEventsTime)
                {
                    DayCycleCompleted = false;
                }
            }
        }

        private void UpdateDayNightMusic()
        {
            if (bgmInstance.isValid())
            {
                bgmInstance.setParameterByName("hours", TimeOfDay);
                return;
            }

            if (!GameFlowManager.IsPlaying || dayNightBGMEvent.IsNull)
                return;

            AudioManager.GetOrCreate();
            // Tạo nhạc nền một lần rồi cập nhật hours theo giờ trong game để FMOD chuyển nhạc liền mạch.
            bgmInstance = FMODUnity.RuntimeManager.CreateInstance(dayNightBGMEvent);
            if (bgmInstance.isValid())
            {
                bgmInstance.setParameterByName("hours", TimeOfDay);
                // FMOD bắt đầu nhạc ngày đêm với giá trị hours đã đặt ngay trước đó.
                bgmInstance.start();
            }
        }

        private void OnDestroy()
        {
            if (bgmInstance.isValid())
            {
                bgmInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                bgmInstance.release();
            }
        }

        //This function is called whenever we want to reset all events
        public void ResetEvents()
        {
            foreach (var eventInfo in events)
            {
                eventInfo.executed = false;
            }
        }

        private void UpdateLighting(float timePercent)
        {
            //Set ambient and fog
            RenderSettings.ambientLight = Preset.AmbientColor.Evaluate(timePercent);
            RenderSettings.fogColor = Preset.FogColor.Evaluate(timePercent);

            //If the directional light is set then rotate and set it's color, I actually rarely use the localRotation because it casts tall shadows unless you clamp the value
            if (SunDirectionalLight != null)
            {
                SunDirectionalLight.color = Preset.DirectionalColor.Evaluate(timePercent);

                Vector3 rotationEuler = Vector3.zero;

                switch (rotationAxis)
                {
                    case RotationAxis.X:
                        rotationEuler = new Vector3((timePercent * 360f) - 90f, SunDirectionalLight.transform.localRotation.y, SunDirectionalLight.transform.localRotation.z);
                        break;
                    case RotationAxis.Y:
                        rotationEuler = new Vector3(SunDirectionalLight.transform.localRotation.x, (timePercent * 360f) - 90f, SunDirectionalLight.transform.localRotation.z);
                        break;
                }
                SunDirectionalLight.transform.rotation = Quaternion.Euler(rotationEuler);


                //Changes light intensity (and a shader parameter) depending on timePercent
                if (timePercent < morningInterval.x || timePercent > afterNoonInterval.y)
                {
                    // Night
                    intensity = lightIntensity.x;
                    skyboxParam = 1f;
                    _shadowStrength = 0f;
                }
                else if (timePercent >= morningInterval.x && timePercent <= morningInterval.y)
                {
                    // Morning
                    float morningNormalizedTime = (timePercent - morningInterval.x) / (morningInterval.y - morningInterval.x);
                    intensity = Mathf.Lerp(lightIntensity.x, lightIntensity.y, morningNormalizedTime);

                    if (IsSkyBoxOn)
                        skyboxParam = Mathf.Lerp(1f, 0f, morningNormalizedTime);

                    _shadowStrength = Mathf.Lerp(0f, shadowStrength, morningNormalizedTime);
                }
                else if (timePercent > morningInterval.y && timePercent < afterNoonInterval.x)
                {
                    // Day
                    intensity = lightIntensity.y;
                    skyboxParam = 0f;
                    _shadowStrength = shadowStrength;
                }
                else if (timePercent >= afterNoonInterval.x && timePercent <= afterNoonInterval.y)
                {
                    // Afternoon
                    float afternoonNormalizedTime = (timePercent - afterNoonInterval.x) / (afterNoonInterval.y - afterNoonInterval.x);
                    intensity = Mathf.Lerp(lightIntensity.y, lightIntensity.x, afternoonNormalizedTime);

                    if (IsSkyBoxOn)
                        skyboxParam = Mathf.Lerp(0f, 1f, afternoonNormalizedTime);

                    _shadowStrength = Mathf.Lerp(0f, shadowStrength, afternoonNormalizedTime);
                }

                // Set light intensity and shadow strength
                SunDirectionalLight.intensity = intensity;
                if (IsShadowChangeOn)
                    SunDirectionalLight.shadowStrength = _shadowStrength;

                // Set skybox parameter
                if (IsSkyBoxOn && skyboxMat != null && !string.IsNullOrEmpty(customPropertyName))
                {
                    skyboxMat.SetFloat(customPropertyName, skyboxParam);
                }

            }

        }

        private void UpdateMoonLighting(float timePercent)
        {
            if (timePercent < morningInterval.x || timePercent > afterNoonInterval.y)
            {
                // Night
                MoonDirectionalLight.intensity = MoonIntensity.y;
                MoonDirectionalLight.shadowStrength = MoonShadowStrength;
            }
            else if (timePercent >= morningInterval.x && timePercent <= morningInterval.y)
            {
                // Morning
                float morningNormalizedTime = (timePercent - morningInterval.x) / (morningInterval.y - morningInterval.x);
                float morningIntensity = Mathf.Lerp(MoonIntensity.y, MoonIntensity.x, morningNormalizedTime);
                float morningShadowStrength = Mathf.Lerp(MoonShadowStrength, 1f, morningNormalizedTime);
                MoonDirectionalLight.intensity = morningIntensity;
                MoonDirectionalLight.shadowStrength = morningShadowStrength;
            }
            else if (timePercent > morningInterval.y && timePercent < afterNoonInterval.x)
            {
                // Day
                MoonDirectionalLight.intensity = MoonIntensity.x;
                MoonDirectionalLight.shadowStrength = 0f;
            }
            else if (timePercent >= afterNoonInterval.x && timePercent <= afterNoonInterval.y)
            {
                // Afternoon
                float afternoonNormalizedTime = (timePercent - afterNoonInterval.x) / (afterNoonInterval.y - afterNoonInterval.x);
                float afternoonIntensity = Mathf.Lerp(MoonIntensity.x, MoonIntensity.y, afternoonNormalizedTime);
                float afternoonShadowStrength = Mathf.Lerp(0f, MoonShadowStrength, afternoonNormalizedTime);
                MoonDirectionalLight.intensity = afternoonIntensity;
                MoonDirectionalLight.shadowStrength = afternoonShadowStrength;
            }

            if (IsMoonRotationOn)
            {
                Vector3 rotationEuler = Vector3.zero;
                switch (rotationAxis)
                {
                    case RotationAxis.X:
                        rotationEuler = new Vector3((timePercent * 360f) + 90f, MoonDirectionalLight.transform.localRotation.y, MoonDirectionalLight.transform.localRotation.z);
                        break;
                    case RotationAxis.Y:
                        rotationEuler = new Vector3(MoonDirectionalLight.transform.localRotation.x, (timePercent * 360f) + 90f, MoonDirectionalLight.transform.localRotation.z);
                        break;
                }
                MoonDirectionalLight.transform.localRotation = Quaternion.Euler(rotationEuler);
            }
        }

        //Try to find a directional light and skybox material to use if we haven't set one
        private void OnValidate()
        {
            if (SunDirectionalLight == null)
            {
                SunDirectionalLight = RenderSettings.sun;
                if (SunDirectionalLight == null)
                {
                    foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    {
                        if (light.type != LightType.Directional) continue;
                        SunDirectionalLight = light;
                        break;
                    }
                }
            }

            if (skyboxMat == null) skyboxMat = RenderSettings.skybox;

            //------Moon
            if (IsMoonActive && MoonDirectionalLight != null)
            {
                UpdateMoonLighting(TimeOfDay / 24f);
            }
        }
    }
}
