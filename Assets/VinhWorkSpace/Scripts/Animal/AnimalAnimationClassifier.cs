using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Quản lý việc quét, phân loại animation clip (di chuyển, đứng yên, bay, hạ cánh, đi bộ)
/// và ánh xạ tốc độ tương ứng cho sinh vật trong LumiWorld.
/// </summary>
public static class AnimalAnimationClassifier
{
    /// <summary>
    /// Tự động quét và phân loại animation thành 2 nhóm: Di chuyển (moveClips) & Đứng yên (idleClips)
    /// </summary>
    public static void ClassifyAvailableAnimations(
        Animation anim,
        List<string> moveClips,
        List<string> idleClips,
        ref AnimalLocomotionType locomotionType,
        ref bool isAirborne,
        ref float targetAltitudeOffset,
        ref float currentAltitudeOffset,
        float yOffset,
        float flightAltitude,
        bool autoDetectFlying)
    {
        moveClips.Clear();
        idleClips.Clear();

        if (anim == null) return;

        foreach (AnimationState state in anim)
        {
            string cName = state.name;

            // BỎ QUA HOÀN TOÀN Rest_Pose / BindPose (T-pose tĩnh của exporter 3D), Death/Die/Dead và Fall
            if (cName.IndexOf("Rest_Pose", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cName.IndexOf("RestPose", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cName.IndexOf("BindPose", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cName.IndexOf("Death", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cName.IndexOf("Dead", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cName.IndexOf("Die", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cName.IndexOf("Fall", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                continue;
            }

            // Tách riêng clip Sleep (Island 5 Solumbra Dormant cycle) khỏi idleClips để không phát nhầm khi đang thức
            // và không làm sinh vật bay có HasGroundCapabilities == true.
            if (IsSleepAnimation(cName))
            {
                state.wrapMode = WrapMode.Loop;
                continue;
            }

            if (IsMovementAnimation(cName))
            {
                state.wrapMode = WrapMode.Loop;
                moveClips.Add(cName);
            }
            else
            {
                if (cName.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cName.IndexOf("Rest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cName.IndexOf("Sit", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    state.wrapMode = WrapMode.Loop;
                }
                idleClips.Add(cName);
            }
        }

        // The Flap requirement applies only to flight. Swimming and amphibious locomotion retain their authored mode.
        bool hasFlapClip = HasFlapAnimation(anim);

        if (!hasFlapClip)
        {
            if (locomotionType == AnimalLocomotionType.Flying)
                locomotionType = AnimalLocomotionType.Ground;
            isAirborne = false;
            targetAltitudeOffset = yOffset;
            currentAltitudeOffset = yOffset;
        }
        else if (autoDetectFlying || locomotionType == AnimalLocomotionType.Flying)
        {
            locomotionType = AnimalLocomotionType.Flying;
            isAirborne = true;
            targetAltitudeOffset = flightAltitude;
            currentAltitudeOffset = flightAltitude;
        }

        // Fallback an toàn nếu không phân loại được
        if (moveClips.Count == 0 && idleClips.Count == 0)
        {
            foreach (AnimationState state in anim)
            {
                if (state.name.IndexOf("Rest", StringComparison.OrdinalIgnoreCase) < 0 &&
                    state.name.IndexOf("Death", StringComparison.OrdinalIgnoreCase) < 0 &&
                    state.name.IndexOf("Die", StringComparison.OrdinalIgnoreCase) < 0 &&
                    !IsSleepAnimation(state.name))
                {
                    idleClips.Add(state.name);
                }
            }
        }
    }

    /// <summary>
    /// Kiểm tra xem tên animation có phải clip ngủ (Sleep) dành riêng cho pha Dormant (Island 5 Solumbra) hay không.
    /// </summary>
    public static bool IsSleepAnimation(string name)
    {
        return !string.IsNullOrEmpty(name) &&
               name.IndexOf("Sleep", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// Tìm và cấu hình Loop cho clip Sleep (nếu model có), tách biệt hoàn toàn với idleClips.
    /// </summary>
    public static string GetSleepClip(Animation anim)
    {
        if (anim == null) return string.Empty;

        string fallback = string.Empty;
        foreach (AnimationState state in anim)
        {
            if (state == null || string.IsNullOrEmpty(state.name)) continue;
            if (string.Equals(state.name, "Sleep", StringComparison.OrdinalIgnoreCase))
            {
                state.wrapMode = WrapMode.Loop;
                return state.name;
            }
            if (string.IsNullOrEmpty(fallback) && IsSleepAnimation(state.name))
            {
                state.wrapMode = WrapMode.Loop;
                fallback = state.name;
            }
        }
        return fallback;
    }

    /// <summary>
    /// Kiểm tra xem mô hình động vật có animation clip "Flap" (đập cánh) hay không.
    /// </summary>
    public static bool HasFlapAnimation(Animation anim)
    {
        if (anim == null) return false;

        foreach (AnimationState state in anim)
        {
            if (state != null && !string.IsNullOrEmpty(state.name))
            {
                if (state.name.IndexOf("Flap", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Kiểm tra xem tên animation có phải thuộc nhóm di chuyển hay không.
    /// </summary>
    public static bool IsMovementAnimation(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;

        return name.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Trot", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Swim", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Fly", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Glide", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Flap", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Fetch", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Hop", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static bool HasSwimAnimation(List<string> moveClips)
    {
        if (moveClips == null) return false;
        return moveClips.Exists(c => c.IndexOf("Swim", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    public static string GetSwimClip(List<string> moveClips)
    {
        if (moveClips == null || moveClips.Count == 0) return "";
        string horizontal = moveClips.Find(c =>
            c.IndexOf("Swim_Horizontal", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("SwimHorizontal", StringComparison.OrdinalIgnoreCase) >= 0);
        if (!string.IsNullOrEmpty(horizontal)) return horizontal;

        string anySwim = moveClips.Find(c => c.IndexOf("Swim", StringComparison.OrdinalIgnoreCase) >= 0);
        return anySwim ?? "";
    }

    public static string GetWaterIdleClip(List<string> idleClips, List<string> moveClips)
    {
        if (idleClips != null && idleClips.Count > 0)
        {
            string baseIdle = idleClips.Find(c =>
                c.Equals("Idle", StringComparison.OrdinalIgnoreCase) ||
                c.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!string.IsNullOrEmpty(baseIdle)) return baseIdle;

            string rest = idleClips.Find(c => c.IndexOf("Rest", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!string.IsNullOrEmpty(rest)) return rest;
        }
        string swim = GetSwimClip(moveClips);
        if (!string.IsNullOrEmpty(swim)) return swim;
        return GetGroundIdleClip(idleClips, moveClips);
    }

    /// <summary>
    /// Tìm clip bay phù hợp nhất (Flap / Glide / Fly)
    /// </summary>
    public static string GetFlightClip(List<string> moveClips, bool preferHover = false)
    {
        if (moveClips == null || moveClips.Count == 0) return "";

        if (preferHover)
        {
            string flapClip = moveClips.Find(c => c.IndexOf("Flap", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!string.IsNullOrEmpty(flapClip)) return flapClip;
        }

        string flyClip = moveClips.Find(c =>
            c.IndexOf("Fly", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("Glide", StringComparison.OrdinalIgnoreCase) >= 0);
        if (!string.IsNullOrEmpty(flyClip)) return flyClip;

        string anyFlight = moveClips.Find(c => c.IndexOf("Flap", StringComparison.OrdinalIgnoreCase) >= 0);
        if (!string.IsNullOrEmpty(anyFlight)) return anyFlight;

        return moveClips[0];
    }

    /// <summary>
    /// Kiểm tra loài này có clip nghỉ ngơi hợp lệ dưới mặt đất không
    /// </summary>
    public static bool HasGroundCapabilities(List<string> idleClips)
    {
        return idleClips != null && idleClips.Count > 0;
    }

    /// <summary>
    /// Kiểm tra loài này có clip đi lại dưới mặt cỏ không (Walk, Trot, Hop, Fetch, Bite)
    /// </summary>
    public static bool HasGroundWalk(List<string> moveClips)
    {
        if (moveClips == null) return false;
        return moveClips.Exists(c =>
            c.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("Hop", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("Trot", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("Fetch", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    /// <summary>
    /// Lấy clip nghỉ ngơi hợp lệ dưới đất
    /// </summary>
    public static string GetGroundIdleClip(List<string> idleClips, List<string> moveClips)
    {
        if (idleClips == null || idleClips.Count == 0) return GetFlightClip(moveClips, preferHover: true);

        string baseIdle = idleClips.Find(c =>
            c.Equals("Idle", StringComparison.OrdinalIgnoreCase) ||
            c.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0);

        string secondaryIdle = idleClips.Find(c =>
            c.IndexOf("Eat", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("Graze", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("Sit", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("Rest", StringComparison.OrdinalIgnoreCase) >= 0 ||
            c.IndexOf("Happy", StringComparison.OrdinalIgnoreCase) >= 0);

        float roll = Random.value;
        if (roll < 0.75f && !string.IsNullOrEmpty(baseIdle))
        {
            return baseIdle;
        }
        if (roll < 0.96f && !string.IsNullOrEmpty(secondaryIdle))
        {
            return secondaryIdle;
        }

        return idleClips[Random.Range(0, idleClips.Count)];
    }

    /// <summary>
    /// Lấy clip đi lại dưới mặt đất
    /// </summary>
    public static string GetGroundMoveClip(List<string> moveClips, List<string> idleClips, bool isLongDistance = false)
    {
        if (moveClips == null || moveClips.Count == 0)
        {
            if (idleClips != null && idleClips.Count > 0) return idleClips[0];
            return "";
        }

        string walkClip = moveClips.Find(c => c.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0);
        string trotClip = moveClips.Find(c => c.IndexOf("Trot", StringComparison.OrdinalIgnoreCase) >= 0);
        string runClip = moveClips.Find(c => c.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0);
        string hopClip = moveClips.Find(c => c.IndexOf("Fetch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             c.IndexOf("Hop", StringComparison.OrdinalIgnoreCase) >= 0);

        if (isLongDistance && Random.value < 0.45f && !string.IsNullOrEmpty(runClip))
        {
            return runClip;
        }

        if (!string.IsNullOrEmpty(walkClip)) return walkClip;
        if (!string.IsNullOrEmpty(trotClip)) return trotClip;
        if (!string.IsNullOrEmpty(runClip)) return runClip;
        if (!string.IsNullOrEmpty(hopClip)) return hopClip;

        // Pure aquatic fallback if no ground walk exists
        string swimClip = GetSwimClip(moveClips);
        if (!string.IsNullOrEmpty(swimClip)) return swimClip;

        if (idleClips != null && idleClips.Count > 0) return idleClips[0];
        return moveClips[0];
    }

    /// <summary>
    /// Xác định tốc độ di chuyển tương ứng với tên animation clip
    /// </summary>
    public static float GetSpeedForClip(
        string clipName,
        AnimalLocomotionType locomotionType,
        bool isAirborne,
        float walkSpeed,
        float runSpeed,
        float swimSpeed,
        float flySpeed)
    {
        if (string.IsNullOrEmpty(clipName)) return (locomotionType == AnimalLocomotionType.Flying) ? flySpeed : walkSpeed;

        if (clipName.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0) return runSpeed;
        if (clipName.IndexOf("Swim", StringComparison.OrdinalIgnoreCase) >= 0) return swimSpeed;
        if (clipName.IndexOf("Fly", StringComparison.OrdinalIgnoreCase) >= 0 ||
            clipName.IndexOf("Glide", StringComparison.OrdinalIgnoreCase) >= 0 ||
            clipName.IndexOf("Flap", StringComparison.OrdinalIgnoreCase) >= 0) return flySpeed;
        if (clipName.IndexOf("Fetch", StringComparison.OrdinalIgnoreCase) >= 0 ||
            clipName.IndexOf("Hop", StringComparison.OrdinalIgnoreCase) >= 0 ||
            clipName.IndexOf("Bite", StringComparison.OrdinalIgnoreCase) >= 0) return walkSpeed * 1.15f;

        if (locomotionType == AnimalLocomotionType.Flying && isAirborne) return flySpeed;

        return walkSpeed;
    }
}

