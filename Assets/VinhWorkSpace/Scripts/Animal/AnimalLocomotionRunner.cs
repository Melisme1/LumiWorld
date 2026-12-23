using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Chuyên trách thực thi các Coroutine vận động học (Kinematic Locomotion),
/// bám địa hình, nghiêng cánh bay (banking), nhấp nhô (bobbing), trượt va chạm và chống kẹt
/// cho AI động vật LumiWorld.
/// </summary>
public static class AnimalLocomotionRunner
{
    private static readonly Vector3[] EdgeNormals = System.Array.ConvertAll(new[] { 0, 1, 2, 3, 4, 5 },
        direction => HexMetrics.HexToWorldPosition(default(HexCoordinates).GetNeighbor(direction), 0f).normalized);

    public static void SeparateInitialPosition(AnimalMovementAI ai)
    {
        var activeAnimals = AnimalMovementAI.GetActiveAnimals();

        // 1. Tách khỏi các con thú khác nếu bị trùng tọa độ khi spawn
        for (int i = 0; i < activeAnimals.Count; i++)
        {
            AnimalMovementAI other = activeAnimals[i];
            if (other == null || other == ai) continue;

            float heightDiff = Mathf.Abs(ai.transform.position.y - other.transform.position.y);
            if (heightDiff > 0.65f) continue;

            Vector3 diff = ai.transform.position - other.transform.position;
            diff.y = 0f;
            float dist = diff.magnitude;
            float minAllowed = ai.PersonalRadius + other.PersonalRadius;

            if (dist < minAllowed)
            {
                int myIdx = activeAnimals.IndexOf(ai);
                float angle = (myIdx * (360f / Mathf.Max(activeAnimals.Count, 3))) * Mathf.Deg2Rad;
                Vector3 scatter = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ai.PersonalRadius * 0.8f);
                Vector3 scatteredPos = ClampToValidHabitat(ai, ai.transform.position + scatter, ai.transform.position);
                float surfaceY = GetSurfaceYAt(ai, scatteredPos);
                ai.currentWorldY = surfaceY + ai.currentAltitudeOffset;
                ai.transform.position = new Vector3(scatteredPos.x, ai.currentWorldY, scatteredPos.z);
                break;
            }
        }

        // 2. Tách khỏi gốc cây, tảng đá nếu spawn đè lên prop
        if (ai.LocomotionType != AnimalLocomotionType.Flying || !ai.IsAirborne)
        {
            Vector3 center = HexMetrics.HexToWorldPosition(ai.currentHex, ai.transform.position.y);
            for (int pass = 0; pass < 3; pass++)
            {
                AnimalObstacleScanner.GetNearbyObstacles(ai.worldGen, ai.transform.position, 1.0f, ai.tempNearbyObstacles);
                bool adjusted = false;
                for (int o = 0; o < ai.tempNearbyObstacles.Count; o++)
                {
                    AnimalMovementAI.TileObstacle obs = ai.tempNearbyObstacles[o];
                    Vector3 diff = ai.transform.position - obs.worldPos;
                    diff.y = 0f;
                    float dist = diff.magnitude;
                    float minSafe = obs.radius + AnimalMovementAI.PropObstacleBodyRadius;
                    if (dist < minSafe)
                    {
                        Vector3 pushNorm = (dist > 0.001f) ? (diff / dist) : (ai.transform.position - center).normalized;
                        if (pushNorm.sqrMagnitude < 0.001f) pushNorm = Vector3.forward;
                        Vector3 safePos = obs.worldPos + pushNorm * (minSafe + 0.04f);
                        Vector3 clamped = ClampToValidHabitat(ai, safePos, ai.transform.position);
                        float surfaceY = GetSurfaceYAt(ai, clamped);
                        ai.currentWorldY = surfaceY + ai.currentAltitudeOffset;
                        ai.transform.position = new Vector3(clamped.x, ai.currentWorldY, clamped.z);
                        adjusted = true;
                        break;
                    }
                }
                if (!adjusted) break;
            }
        }
    }

    public static void ResolveOverlaps(AnimalMovementAI ai)
    {
        var activeAnimals = AnimalMovementAI.GetActiveAnimals();
        if (activeAnimals.Count <= 1) return;

        Vector3 myPos = ai.transform.position;
        Vector3 totalPush = Vector3.zero;
        int overlapCount = 0;

        for (int i = 0; i < activeAnimals.Count; i++)
        {
            AnimalMovementAI other = activeAnimals[i];
            if (other == null || other == ai) continue;

            float heightDiff = Mathf.Abs(myPos.y - other.transform.position.y);
            if (heightDiff > 0.65f) continue;

            Vector3 otherPos = other.transform.position;
            Vector3 diff = myPos - otherPos;
            diff.y = 0f;

            float dist = diff.magnitude;
            float minAllowedDist = ai.PersonalRadius + other.PersonalRadius;

            if (dist < minAllowedDist)
            {
                Vector3 pushDir;
                if (dist < 0.001f)
                {
                    int idx = activeAnimals.IndexOf(ai);
                    float angle = (idx * (360f / Mathf.Max(activeAnimals.Count, 3))) * Mathf.Deg2Rad;
                    pushDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)).normalized;
                    dist = 0.001f;
                }
                else
                {
                    pushDir = diff / dist;
                }

                float overlap = minAllowedDist - dist;
                float threshold = ai.IsMoving ? 0.045f : 0.02f;
                if (overlap > threshold)
                {
                    totalPush += pushDir * overlap;
                    overlapCount++;
                }
            }
        }

        if (overlapCount > 0)
        {
            Vector3 avgPush = totalPush / overlapCount;
            Vector3 targetPos = myPos + avgPush;
            float speedFactor = ai.IsMoving ? 0.45f : 1.0f;
            Vector3 pushedPos = Vector3.MoveTowards(myPos, targetPos, ai.SeparationSpeed * speedFactor * Time.deltaTime);
            Vector3 newPos = ClampToValidHabitat(ai, pushedPos, myPos);
            if (!ai.IsPointTraversable(newPos)) newPos = myPos;

            UpdateElevationAndBanking(ai, newPos, Vector3.zero);
            ai.UpdateCurrentHexFromPosition();
        }
    }

    public static void UpdateElevationAndBanking(AnimalMovementAI ai, Vector3 flatPos, Vector3 moveDir)
    {
        ai.currentAltitudeOffset = Mathf.MoveTowards(ai.currentAltitudeOffset, ai.targetAltitudeOffset, ai.AltitudeSmoothSpeed * Time.deltaTime);

        float targetWorldY = ai.ComputeTargetWorldYAt(flatPos);
        float verticalSpeed = ai.LocomotionType == AnimalLocomotionType.Flying
            ? ai.AltitudeSmoothSpeed * 1.5f
            : Mathf.Max(2.4f, ai.AltitudeSmoothSpeed * 1.15f);
        ai.currentWorldY = Mathf.MoveTowards(ai.currentWorldY, targetWorldY, verticalSpeed * Time.deltaTime);

        float bobbing = 0f;
        if (ai.IsDormantSleeping)
        {
            if (ai.LocomotionType == AnimalLocomotionType.Flying && ai.SleepBobbingAmplitude > 0.0001f)
            {
                bobbing = Mathf.Sin(Time.time * 1.15f + (ai.GetEntityId().GetHashCode() & 0xFF) * 0.17f) * ai.SleepBobbingAmplitude;
            }
            else if (ai.IsInWater)
            {
                bobbing = Mathf.Sin(Time.time * 1.25f + (ai.GetEntityId().GetHashCode() & 0xFF) * 0.13f) * 0.008f;
            }
        }
        else if (ai.LocomotionType == AnimalLocomotionType.Flying && ai.IsAirborne)
        {
            bobbing = Mathf.Sin(Time.time * ai.FlightBobbingFrequency) * ai.FlightBobbingAmplitude;
        }
        else if (ai.IsInWater)
        {
            bobbing = Mathf.Sin(Time.time * 2.3f + (ai.GetEntityId().GetHashCode() & 0xFF) * 0.13f) * 0.012f;
        }

        ai.transform.position = new Vector3(flatPos.x, ai.currentWorldY + bobbing, flatPos.z);

        if (!ai.IsDormantSleeping && ai.LocomotionType == AnimalLocomotionType.Flying && ai.IsAirborne && moveDir.sqrMagnitude > 0.001f)
        {
            float turnAngle = Vector3.SignedAngle(ai.transform.forward, moveDir, Vector3.up);
            float targetBank = Mathf.Clamp(-turnAngle * 0.45f, -ai.MaxBankAngle, ai.MaxBankAngle);
            ai.currentBankAngle = Mathf.MoveTowards(ai.currentBankAngle, targetBank, ai.BankSpeed * 25f * Time.deltaTime);
        }
        else
        {
            ai.currentBankAngle = Mathf.MoveTowards(ai.currentBankAngle, 0f, ai.BankSpeed * 20f * Time.deltaTime);
            if (ai.LocomotionType == AnimalLocomotionType.Flying && (ai.IsAirborne || ai.IsDormantSleeping) && !ai.IsMoving)
            {
                Vector3 rot = ai.transform.eulerAngles;
                if (Mathf.Abs(Mathf.DeltaAngle(rot.z, ai.currentBankAngle)) > 0.01f)
                {
                    ai.transform.rotation = Quaternion.Euler(rot.x, rot.y, Mathf.MoveTowardsAngle(rot.z, ai.currentBankAngle, ai.BankSpeed * 20f * Time.deltaTime));
                }
            }
        }
    }

    public static Vector3 ClampToValidHabitat(AnimalMovementAI ai, Vector3 candidatePos, Vector3 fallbackPos)
    {
        if (!ai.IsPointTraversable(fallbackPos)) return fallbackPos;
        Vector3 stop = ReachableAlongSegment(ai, fallbackPos, candidatePos);
        if ((stop - candidatePos).sqrMagnitude < 0.000001f) return stop;

        // Slide the remaining movement along the exposed hex edge. Snap-to-centre
        // corrections would spend more than the available movement in this frame.
        float clearance = GetBoundaryClearance(ai, stop, out Vector3 outward);
        if (clearance > ai.BoundaryMargin + 0.025f) return stop;
        Vector3 slide = Vector3.ProjectOnPlane(candidatePos - stop, outward);
        return ReachableAlongSegment(ai, stop, stop + slide);
    }

    internal static float GetBoundaryClearance(AnimalMovementAI ai, Vector3 position, out Vector3 outward)
    {
        HexCoordinates hex = HexMetrics.WorldToHex(position);
        Vector3 local = position - HexMetrics.HexToWorldPosition(hex, position.y);
        float nearest = float.PositiveInfinity;
        outward = Vector3.zero;
        for (int direction = 0; direction < EdgeNormals.Length; direction++)
        {
            float clearance = HexMetrics.InnerRadius - Vector3.Dot(local, EdgeNormals[direction]);
            if (clearance >= nearest || ai.CanMoveToHex(hex.GetNeighbor(direction))) continue;
            nearest = clearance;
            outward = EdgeNormals[direction];
        }
        return nearest;
    }

    private static Vector3 ReachableAlongSegment(AnimalMovementAI ai, Vector3 start, Vector3 end)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / 0.07f));
        float reachable = 0f;
        for (int i = 1; i <= steps; i++)
        {
            float next = (float)i / steps;
            if (ai.IsPointTraversable(Vector3.Lerp(start, end, next)))
            {
                reachable = next;
                continue;
            }

            for (int split = 0; split < 7; split++)
            {
                float test = (reachable + next) * 0.5f;
                if (ai.IsPointTraversable(Vector3.Lerp(start, end, test))) reachable = test;
                else next = test;
            }
            return Vector3.Lerp(start, end, reachable);
        }
        return end;
    }

    public static float GetSurfaceYAt(AnimalMovementAI ai, Vector3 worldPos)
    {
        HexCoordinates hex = HexMetrics.WorldToHex(worldPos);
        if (ai.worldGen != null && ai.worldGen.MapTiles.TryGetValue(hex, out GameObject tileObj) && tileObj != null)
        {
            var surface = tileObj.GetComponent<HexTileInfo>()?.biomeSurface;
            if (surface != null && surface.TryGetHeight(worldPos, out float height)) return height;
            var (topY, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tileObj);
            return topY;
        }
        return HexMetrics.TileHeight;
    }

    public static Vector3 PickDestination(AnimalMovementAI ai)
    {
        HexCoordinates targetHex = ai.currentHex;
        List<HexCoordinates> roamableHexes = new List<HexCoordinates>();
        ai.GetRoamableHexes(roamableHexes);

        // Work through adjacent members so a concave cluster never needs a shortcut over a gap.
        roamableHexes.RemoveAll(hex => hex.DistanceTo(ai.currentHex) > 1);
        if (roamableHexes.Count > 1 && Random.value > Mathf.Min(ai.StayInCurrentHexChance, 0.24f))
        {
            int homeIndex = roamableHexes.IndexOf(ai.currentHex);
            int candidate = Random.Range(0, homeIndex < 0 ? roamableHexes.Count : roamableHexes.Count - 1);
            if (homeIndex >= 0 && candidate >= homeIndex) candidate++;
            targetHex = roamableHexes[candidate];
        }

        float targetSurfaceY = HexMetrics.TileHeight;
        if (ai.worldGen != null && ai.worldGen.MapTiles.TryGetValue(targetHex, out GameObject tTileObj) && tTileObj != null)
        {
            var (topY, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tTileObj);
            targetSurfaceY = topY;
        }

        Vector3 hexCenter = HexMetrics.HexToWorldPosition(targetHex, targetSurfaceY);

        if (ai.LocomotionType == AnimalLocomotionType.Flying && ai.IsAirborne)
        {
            Vector3 bestCandidate = hexCenter;
            float bestDistSqr = -1f;
            Vector3 myFlat = new Vector3(ai.transform.position.x, hexCenter.y, ai.transform.position.z);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 randomOffset = Random.insideUnitCircle * ai.MaxWanderRadius;
                Vector3 airCandidate = new Vector3(hexCenter.x + randomOffset.x, hexCenter.y, hexCenter.z + randomOffset.y);
                if (ai.IsPointTraversable(airCandidate))
                {
                    float dSqr = (airCandidate - myFlat).sqrMagnitude;
                    if (dSqr > bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        bestCandidate = airCandidate;
                    }
                    if (dSqr >= 0.36f) break;
                }
            }
            ai.lastTargetDestination = bestCandidate;
            return bestCandidate;
        }

        // For AquaticOnly or Amphibious creatures: allow sampling points inside water ponds too
        if (ai.WaterCapability == AnimalWaterCapability.AquaticOnly || ai.WaterCapability == AnimalWaterCapability.Amphibious)
        {
            bool preferWaterSample = ai.WaterCapability == AnimalWaterCapability.AquaticOnly || Random.value < 0.50f;
            if (preferWaterSample)
            {
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    HexCoordinates sampleHex = roamableHexes.Count > 0
                        ? roamableHexes[Random.Range(0, roamableHexes.Count)]
                        : targetHex;
                    Vector3 sCenter = HexMetrics.HexToWorldPosition(sampleHex, targetSurfaceY);
                    Vector2 jitter = Random.insideUnitCircle * Mathf.Min(ai.SafeHexRadius * 0.85f, 0.70f);
                    Vector3 cand = new Vector3(sCenter.x + jitter.x, targetSurfaceY, sCenter.z + jitter.y);
                    if (!ai.IsPointTraversable(cand)) continue;
                    if (ai.TrySampleWaterAt(cand, out _, out _, out float depth) && depth >= AnimalMovementAI.EnterWaterDepth)
                    {
                        if ((cand - ai.transform.position).sqrMagnitude >= 0.16f)
                        {
                            ai.lastTargetDestination = cand;
                            return cand;
                        }
                    }
                }
            }
        }

        ai.lastTargetDestination = AnimalSectorNavigator.PickGroundDestination(
            ai.transform.position, ai.currentHex, targetHex, hexCenter,
            ai.MaxWanderRadius, ai.PreferCameraFacingGlade,
            ai.transform.forward, ai.PersonalRadius, ai, AnimalMovementAI.GetActiveAnimals(),
            ai.tempNearbyObstacles, ai.worldGen, ai.IsPointTraversable);

        return ai.lastTargetDestination;
    }

    public static IEnumerator MoveToTargetRoutine(AnimalMovementAI ai, Vector3 targetWorldPos, float speed, string moveClip)
    {
        ai.isMoving = true;

        Vector3 startFlatDiff = targetWorldPos - ai.transform.position;
        startFlatDiff.y = 0f;
        if (startFlatDiff.sqrMagnitude < 0.008f)
        {
            ai.StopMoveAnimation(moveClip);
            ai.isMoving = false;
            yield break;
        }

        float maxDuration = 7.0f;
        float elapsed = 0f;
        float blockedTimer = 0f;
        float stuckCheckTimer = 0f;
        int consecutiveStuckCount = 0;
        Vector3 windowStartPos = ai.transform.position;
        Vector3 smoothedAvoidance = Vector3.zero;
        string activeMoveClip = moveClip;
        float activeSpeed = speed;
        float currentSpeed = 0f;
        Vector3 travelDirection = Vector3.zero;

        bool shouldTurnInPlace = ai.TurnBeforeWalking && (!ai.IsAirborne || ai.LocomotionType != AnimalLocomotionType.Flying);
        if (shouldTurnInPlace)
        {
            Vector3 initialDir = targetWorldPos - ai.transform.position;
            initialDir.y = 0f;

            if (initialDir.sqrMagnitude > 0.001f)
            {
                ai.PlayIdleAnimation();

                Quaternion faceRot = Quaternion.LookRotation(initialDir);
                float turnElapsed = 0f;
                while (ai.IsMoving && !ai.HasPendingFlee && Quaternion.Angle(ai.transform.rotation, faceRot) > ai.TurnThresholdAngle && turnElapsed < 0.75f)
                {
                    turnElapsed += Time.deltaTime;
                    ai.transform.rotation = Quaternion.RotateTowards(ai.transform.rotation, faceRot, ai.RotationSpeed * Time.deltaTime);
                    UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
                    yield return null;
                }
            }
        }

        // Ensure clip & speed match current water state before stepping
        if (ai.LocomotionType != AnimalLocomotionType.Flying)
        {
            ai.UpdateWaterStateAt(ai.transform.position, forceImmediate: false);
            if (ai.IsInWater)
            {
                string swimClip = AnimalAnimationClassifier.GetSwimClip(ai.moveClips);
                if (!string.IsNullOrEmpty(swimClip)) activeMoveClip = swimClip;
                activeSpeed = ai.SwimSpeed;
            }
        }

        ai.PlayMoveAnimation(activeMoveClip);

        while (ai.IsMoving && !ai.HasPendingFlee && !ai.ShouldBeDormantSleeping() && elapsed < maxDuration && ai.IsPointTraversable(targetWorldPos))
        {
            float dt = Time.deltaTime;
            if (dt <= 0.00001f)
            {
                yield return null;
                continue;
            }
            elapsed += dt;

            Vector3 currentPos = ai.transform.position;
            Vector3 diff = targetWorldPos - currentPos;
            Vector3 flatDir = new Vector3(diff.x, 0f, diff.z);

            if (flatDir.sqrMagnitude < 0.0064f)
            {
                break;
            }

            Vector3 avoidance = AnimalSectorNavigator.ComputeAvoidanceVector(
                currentPos, flatDir.normalized, ai, AnimalMovementAI.GetActiveAnimals(),
                ai.LocomotionType, ai.IsAirborne, ai.PersonalRadius, ai.tempNearbyObstacles,
                ai.worldGen, out bool isBlockedDirectly,
                ai.IsPointTraversable);

            float edgeClearance = GetBoundaryClearance(ai, currentPos, out Vector3 edgeNormal);
            float towardsEdge = Mathf.Max(0f, Vector3.Dot(flatDir.normalized, edgeNormal));
            float edgePressure = (1f - Mathf.InverseLerp(ai.BoundaryMargin, 0.42f, edgeClearance)) * towardsEdge;
            avoidance -= edgeNormal * (edgePressure * 1.25f);

            if (isBlockedDirectly)
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, activeSpeed * 6f * dt);
                blockedTimer += dt;
                if (blockedTimer > 0.18f)
                {
                    ai.StopMoveAnimation(activeMoveClip);
                }
                if (blockedTimer > 0.38f)
                {
                    break;
                }

                UpdateElevationAndBanking(ai, currentPos, Vector3.zero);
                yield return null;
                continue;
            }
            ai.PlayMoveAnimation(activeMoveClip);

            smoothedAvoidance = Vector3.MoveTowards(smoothedAvoidance, avoidance, 6.0f * dt);

            Vector3 moveDir = flatDir.normalized;
            if (smoothedAvoidance.sqrMagnitude > 0.001f)
            {
                Vector3 combined = flatDir.normalized + smoothedAvoidance * ai.AvoidanceWeight;
                if (combined.sqrMagnitude > 0.001f) moveDir = combined.normalized;
            }

            travelDirection = travelDirection == Vector3.zero ? moveDir :
                Vector3.RotateTowards(travelDirection, moveDir, ai.RotationSpeed * Mathf.Deg2Rad * dt, 0f);
            moveDir = travelDirection;

            if (moveDir.sqrMagnitude > 0.001f)
            {
                Quaternion desiredRot = Quaternion.LookRotation(moveDir);
                if (ai.LocomotionType == AnimalLocomotionType.Flying && ai.IsAirborne)
                {
                    ai.transform.rotation = Quaternion.RotateTowards(ai.transform.rotation, desiredRot * Quaternion.Euler(0f, 0f, ai.currentBankAngle), ai.RotationSpeed * dt);
                }
                else
                {
                    ai.transform.rotation = Quaternion.RotateTowards(ai.transform.rotation, desiredRot, ai.RotationSpeed * dt);
                }
            }

            float targetSpeed = Mathf.Min(activeSpeed, flatDir.magnitude * 4.5f) * (1f - edgePressure * 0.55f);
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, activeSpeed * 5f * dt);
            Vector3 step = moveDir * Mathf.Min(currentSpeed * dt, flatDir.magnitude);

            Vector3 candidatePos = currentPos + step;

            if (ai.LocomotionType != AnimalLocomotionType.Flying || !ai.IsAirborne)
            {
                AnimalObstacleScanner.GetNearbyObstacles(ai.worldGen, candidatePos, 0.7f, ai.tempNearbyObstacles);
                for (int pass = 0; pass < 2; pass++)
                {
                    bool hadCollision = false;
                    for (int o = 0; o < ai.tempNearbyObstacles.Count; o++)
                    {
                        AnimalMovementAI.TileObstacle obs = ai.tempNearbyObstacles[o];
                        Vector3 obsDiff = candidatePos - obs.worldPos;
                        obsDiff.y = 0f;
                        float dist = obsDiff.magnitude;
                        float minSafeDist = obs.radius + AnimalMovementAI.PropObstacleBodyRadius;

                        if (dist < minSafeDist)
                        {
                            hadCollision = true;
                            Vector3 pushNorm;
                            if (dist < 0.001f)
                            {
                                Vector3 fromOld = currentPos - obs.worldPos;
                                fromOld.y = 0f;
                                pushNorm = fromOld.sqrMagnitude > 0.001f ? fromOld.normalized : -moveDir;
                            }
                            else
                            {
                                pushNorm = obsDiff / dist;
                            }

                            candidatePos = new Vector3(obs.worldPos.x + pushNorm.x * minSafeDist, candidatePos.y, obs.worldPos.z + pushNorm.z * minSafeDist);
                        }
                    }
                    if (!hadCollision) break;
                }
            }

            candidatePos = currentPos + Vector3.ClampMagnitude(candidatePos - currentPos, step.magnitude);
            Vector3 nextPos = ClampToValidHabitat(ai, candidatePos, currentPos);

            // Prevent LandOnly creatures from stepping into deep water (slide tangentially along the shoreline instead!)
            if ((nextPos - currentPos).sqrMagnitude < 0.05f * step.sqrMagnitude)
            {
                Vector3 right = Vector3.Cross(Vector3.up, moveDir).normalized;
                // A shoreline has no hex-edge normal; follow the side the steering already chose.
                if (Vector3.Dot(avoidance, right) < 0f) right = -right;
                nextPos = ClampToValidHabitat(ai, currentPos + right * (step.magnitude * 0.65f), currentPos);
            }

            // Framerate-independent movement progress check (fixes >100 FPS jitter & Walk<->Idle animation thrashing!)
            float stepDistSqr = (nextPos - currentPos).sqrMagnitude;
            float minExpectedStep = Mathf.Max(0.00015f, currentSpeed * dt * 0.18f);
            if (stepDistSqr < minExpectedStep * minExpectedStep)
            {
                blockedTimer += dt;
                if (blockedTimer > 0.22f)
                {
                    ai.StopMoveAnimation(activeMoveClip);
                    break;
                }
                UpdateElevationAndBanking(ai, currentPos, Vector3.zero);
                yield return null;
                continue;
            }
            blockedTimer = 0f;

            // Smooth mid-stride Land <-> Water state & animation transition for Amphibious creatures (Lotelle & Rivlet)
            if (ai.LocomotionType != AnimalLocomotionType.Flying)
            {
                if (ai.UpdateWaterStateAt(nextPos, forceImmediate: false))
                {
                    if (ai.IsInWater)
                    {
                        string swimClip = AnimalAnimationClassifier.GetSwimClip(ai.moveClips);
                        if (!string.IsNullOrEmpty(swimClip))
                        {
                            activeMoveClip = swimClip;
                            activeSpeed = ai.SwimSpeed;
                            ai.PlayMoveAnimation(activeMoveClip, 0.25f);
                        }
                    }
                    else
                    {
                        string walkClip = AnimalAnimationClassifier.GetGroundMoveClip(ai.moveClips, ai.idleClips, isLongDistance: false);
                        if (!string.IsNullOrEmpty(walkClip))
                        {
                            activeMoveClip = walkClip;
                            activeSpeed = AnimalAnimationClassifier.GetSpeedForClip(
                                activeMoveClip, ai.LocomotionType, false, ai.WalkSpeed, ai.RunSpeed, ai.SwimSpeed, ai.FlySpeed);
                            ai.PlayMoveAnimation(activeMoveClip, 0.25f);
                        }
                    }
                }
            }

            UpdateElevationAndBanking(ai, nextPos, moveDir);
            ai.UpdateCurrentHexFromPosition();

            stuckCheckTimer += dt;
            if (stuckCheckTimer >= 0.40f)
            {
                float netMoved = Vector3.Distance(
                    new Vector3(ai.transform.position.x, 0f, ai.transform.position.z),
                    new Vector3(windowStartPos.x, 0f, windowStartPos.z));
                if (netMoved < 0.04f)
                {
                    consecutiveStuckCount++;
                    if (consecutiveStuckCount >= 2)
                    {
                        break;
                    }
                }
                else
                {
                    consecutiveStuckCount = 0;
                }

                stuckCheckTimer = 0f;
                windowStartPos = ai.transform.position;
            }

            yield return null;
        }

        ai.StopMoveAnimation(activeMoveClip);
        ai.UpdateCurrentHexFromPosition();
        ai.isMoving = false;
    }

    public static IEnumerator LandRoutine(AnimalMovementAI ai)
    {
        if (!ai.IsAirborne || !AnimalAnimationClassifier.HasGroundCapabilities(ai.idleClips)) yield break;

        ai.targetAltitudeOffset = ai.YOffset;

        string descentClip = AnimalAnimationClassifier.GetFlightClip(ai.moveClips, preferHover: true);
        if (ai.anim != null && !string.IsNullOrEmpty(descentClip) && ai.anim.GetClip(descentClip) != null)
        {
            ai.anim.CrossFade(descentClip, 0.2f);
        }

        float landTimer = 0f;
        while (!ai.HasPendingFlee && !ai.ShouldBeDormantSleeping() && Mathf.Abs(ai.currentAltitudeOffset - ai.YOffset) > 0.06f && landTimer < 2.5f)
        {
            if (ai.FarmAI != null && ai.FarmAI.currentState != AnimalState.WanderRandom) yield break;
            landTimer += Time.deltaTime;
            UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
            yield return null;
        }

        if (ai.HasPendingFlee)
        {
            ai.targetAltitudeOffset = ai.FlightAltitude;
            yield break;
        }
        ai.isAirborne = false;
        ai.currentAltitudeOffset = ai.YOffset;

        string groundIdle = AnimalAnimationClassifier.GetGroundIdleClip(ai.idleClips, ai.moveClips);
        if (ai.anim != null && !string.IsNullOrEmpty(groundIdle) && ai.anim.GetClip(groundIdle) != null)
        {
            ai.anim.CrossFade(groundIdle, 0.3f);
        }
    }

    public static IEnumerator TakeoffRoutine(AnimalMovementAI ai)
    {
        if (ai.IsAirborne) yield break;

        string takeoffClip = AnimalAnimationClassifier.GetFlightClip(ai.moveClips, preferHover: true);
        if (ai.anim != null && !string.IsNullOrEmpty(takeoffClip) && ai.anim.GetClip(takeoffClip) != null)
        {
            ai.anim.CrossFade(takeoffClip, 0.2f);
        }

        yield return new WaitForSeconds(0.25f);

        ai.isAirborne = true;
        ai.targetAltitudeOffset = ai.FlightAltitude;

        float takeoffTimer = 0f;
        float targetY = ai.FlightAltitude - 0.15f;
        while (!ai.ShouldBeDormantSleeping() && ai.currentAltitudeOffset < targetY && takeoffTimer < 2.0f)
        {
            if (ai.FarmAI != null && ai.FarmAI.currentState != AnimalState.WanderRandom) yield break;
            takeoffTimer += Time.deltaTime;
            UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
            yield return null;
        }
    }

    public static IEnumerator IdleLookAroundRoutine(AnimalMovementAI ai)
    {
        if (ai.IsAirborne) yield break;

        float turnAngle = Random.Range(-20f, 20f);
        Quaternion targetRot = ai.transform.rotation * Quaternion.Euler(0f, turnAngle, 0f);

        float duration = 1.6f;
        float elapsed = 0f;
        Quaternion startRot = ai.transform.rotation;

        while (elapsed < duration && !ai.IsMoving && !ai.HasPendingFlee && !ai.ShouldBeDormantSleeping())
        {
            if (ai.FarmAI != null && ai.FarmAI.currentState != AnimalState.WanderRandom) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            ai.transform.rotation = Quaternion.Slerp(startRot, targetRot, t);
            UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
            yield return null;
        }
    }

    public static IEnumerator FlyingBehaviorRoutine(AnimalMovementAI ai)
    {
        if (ai.IsAirborne)
        {
            bool canLand = AnimalAnimationClassifier.HasGroundCapabilities(ai.idleClips);
            float rand = Random.value;

            if (canLand && rand < ai.LandChance)
            {
                yield return ai.StartCoroutine(LandRoutine(ai));

                float groundWait = Random.Range(ai.MinIdleTime, ai.MaxIdleTime);
                float elapsed = 0f;
                while (elapsed < groundWait && !ai.IsMoving && !ai.HasPendingFlee && !ai.ShouldBeDormantSleeping())
                {
                    if (ai.FarmAI != null && ai.FarmAI.currentState != AnimalState.WanderRandom) yield break;
                    elapsed += Time.deltaTime;
                    UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
                    yield return null;
                }
            }
            else if (rand < 0.85f && ai.moveClips.Count > 0)
            {
                Vector3 targetWorldPos = PickDestination(ai);
                Vector3 flatDelta = targetWorldPos - ai.transform.position;
                flatDelta.y = 0f;
                // Short airborne repositions (< 0.70m) use Flap so Glide's swoop-soar cycle isn't cut off after 0.3s; longer flights use Glide!
                bool useShortFlap = flatDelta.magnitude < 0.70f;
                string flyClip = AnimalAnimationClassifier.GetFlightClip(ai.moveClips, preferHover: useShortFlap);
                float speed = useShortFlap ? ai.FlySpeed * 0.82f : ai.FlySpeed;
                yield return ai.StartCoroutine(MoveToTargetRoutine(ai, targetWorldPos, speed, flyClip));
            }
            else
            {
                ai.PlayStationaryAnimation();

                float hoverTime = Random.Range(1.8f, 3.5f);
                float elapsed = 0f;
                while (elapsed < hoverTime && !ai.IsMoving && !ai.HasPendingFlee && !ai.ShouldBeDormantSleeping())
                {
                    if (ai.FarmAI != null && ai.FarmAI.currentState != AnimalState.WanderRandom) yield break;
                    elapsed += Time.deltaTime;
                    UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
                    yield return null;
                }
            }
        }
        else
        {
            float rand = Random.value;

            if (rand < 0.40f && AnimalAnimationClassifier.HasGroundWalk(ai.moveClips))
            {
                Vector3 targetWorldPos = PickDestination(ai);
                string walkClip = AnimalAnimationClassifier.GetGroundMoveClip(ai.moveClips, ai.idleClips, isLongDistance: false);
                yield return ai.StartCoroutine(MoveToTargetRoutine(ai, targetWorldPos, ai.WalkSpeed, walkClip));
            }
            else if (rand < 0.65f)
            {
                ai.StopMoveAnimation();
                if (Random.value < ai.IdleTurnChance)
                {
                    yield return ai.StartCoroutine(IdleLookAroundRoutine(ai));
                }

                float waitTime = Random.Range(ai.MinIdleTime, ai.MaxIdleTime);
                float elapsed = 0f;
                while (elapsed < waitTime && !ai.IsMoving && !ai.HasPendingFlee && !ai.ShouldBeDormantSleeping())
                {
                    if (ai.FarmAI != null && ai.FarmAI.currentState != AnimalState.WanderRandom) yield break;
                    elapsed += Time.deltaTime;
                    UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
                    yield return null;
                }
            }
            else
            {
                yield return ai.StartCoroutine(TakeoffRoutine(ai));
            }
        }
    }

    public static IEnumerator GroundBehaviorRoutine(AnimalMovementAI ai)
    {
        bool willMove = (ai.moveClips.Count > 0) && (Random.value > 0.15f);

        if (willMove)
        {
            Vector3 targetWorldPos = PickDestination(ai);
            float moveDistance = Vector3.Distance(ai.transform.position, targetWorldPos);

            if (moveDistance >= 0.08f)
            {
                bool isLongDistance = moveDistance > 0.85f;
                string moveClip = ai.PickMoveClip(isLongDistance);
                float speed = AnimalAnimationClassifier.GetSpeedForClip(
                    moveClip, ai.LocomotionType, ai.IsAirborne, ai.WalkSpeed, ai.RunSpeed, ai.SwimSpeed, ai.FlySpeed);

                yield return ai.StartCoroutine(MoveToTargetRoutine(ai, targetWorldPos, speed, moveClip));
            }

            ai.StopMoveAnimation();

            float waitTime = Random.Range(ai.MinIdleTime, ai.MaxIdleTime);

            if (Random.value < ai.IdleTurnChance)
            {
                yield return ai.StartCoroutine(IdleLookAroundRoutine(ai));
            }

            float idleElapsed = 0f;
            while (idleElapsed < waitTime && !ai.IsMoving && !ai.HasPendingFlee && !ai.ShouldBeDormantSleeping())
            {
                if (ai.FarmAI != null && ai.FarmAI.currentState != AnimalState.WanderRandom) yield break;
                idleElapsed += Time.deltaTime;
                UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
                yield return null;
            }
        }
        else
        {
            ai.StopMoveAnimation();

            float waitTime = Random.Range(1.0f, 1.8f);

            if (Random.value < ai.IdleTurnChance)
            {
                yield return ai.StartCoroutine(IdleLookAroundRoutine(ai));
            }

            float idleElapsed = 0f;
            while (idleElapsed < waitTime && !ai.IsMoving && !ai.HasPendingFlee && !ai.ShouldBeDormantSleeping())
            {
                if (ai.FarmAI != null && ai.FarmAI.currentState != AnimalState.WanderRandom) yield break;
                idleElapsed += Time.deltaTime;
                UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
                yield return null;
            }
        }
    }

    /// <summary>
    /// Chu trình ngủ Dormant của sinh vật Island 5 (Solumbra) khi cụm Biome bước sang pha trái buổi.
    /// Hạ độ cao mượt xuống sleepAltitude (0m chạm đất hoặc 0.20–0.35m low-hover), ổn định góc bank về 0°,
    /// lặp mượt clip "Sleep", và thức dậy mượt khi pha Active quay lại.
    /// </summary>
    public static IEnumerator DormantSleepRoutine(AnimalMovementAI ai)
    {
        ai.isDormantSleeping = true;
        ai.isMoving = false;

        // 1. Sinh vật bay/lơ lửng: hạ mượt độ cao từ flightAltitude xuống sleepAltitude
        if (ai.LocomotionType == AnimalLocomotionType.Flying)
        {
            ai.targetAltitudeOffset = ai.SleepAltitude;
            string descentClip = AnimalAnimationClassifier.GetFlightClip(ai.moveClips, preferHover: true);
            if (ai.anim != null && !string.IsNullOrEmpty(descentClip) && ai.anim.GetClip(descentClip) != null)
            {
                ai.anim.CrossFade(descentClip, 0.22f);
                ai.currentAnimationClip = descentClip;
            }

            float descendTimer = 0f;
            while (ai.ShouldBeDormantSleeping() && !ai.HasPendingFlee &&
                   Mathf.Abs(ai.currentAltitudeOffset - ai.SleepAltitude) > 0.025f && descendTimer < 2.5f)
            {
                descendTimer += Time.deltaTime;
                UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
                yield return null;
            }

            if (ai.ShouldBeDormantSleeping() && !ai.HasPendingFlee)
            {
                ai.currentAltitudeOffset = ai.SleepAltitude;
                ai.isAirborne = ai.SleepAltitude > 0.01f;
            }
        }

        // 2. Phát lặp mượt clip "Sleep" trong suốt pha Dormant
        if (ai.ShouldBeDormantSleeping() && !ai.HasPendingFlee)
        {
            ai.PlaySleepAnimation(0.35f);

            while (ai.ShouldBeDormantSleeping() && !ai.HasPendingFlee)
            {
                if (ai.anim != null && ai.HasSleepClip && !ai.anim.IsPlaying(ai.sleepClip))
                {
                    ai.PlaySleepAnimation(0.25f);
                }
                UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
                yield return null;
            }
        }

        // 3. Thức dậy mượt (Dormant -> Active)
        ai.isDormantSleeping = false;
        if (ai.LocomotionType == AnimalLocomotionType.Flying)
        {
            string wakeClip = AnimalAnimationClassifier.GetFlightClip(ai.moveClips, preferHover: true);
            if (ai.anim != null && !string.IsNullOrEmpty(wakeClip) && ai.anim.GetClip(wakeClip) != null)
            {
                ai.anim.CrossFade(wakeClip, 0.25f);
                ai.currentAnimationClip = wakeClip;
            }

            ai.isAirborne = true;
            ai.targetAltitudeOffset = ai.FlightAltitude;

            float ascendTimer = 0f;
            float wakeTarget = ai.FlightAltitude - 0.12f;
            while (!ai.ShouldBeDormantSleeping() && ai.currentAltitudeOffset < wakeTarget && ascendTimer < 2.0f)
            {
                ascendTimer += Time.deltaTime;
                UpdateElevationAndBanking(ai, ai.transform.position, Vector3.zero);
                yield return null;
            }
        }
        else
        {
            ai.PlayStationaryAnimation();
        }
    }

    public static IEnumerator BehaviorLoopRoutine(AnimalMovementAI ai)
    {
        ai.PlayStationaryAnimation();
        yield return new WaitForSeconds(0.25f);

        while (true)
        {
            if (ai.anim == null) yield break;

            // Island 5 (Solumbra) Dormant/Sleep cycle: khi cụm Biome đang ngủ trái buổi -> vào DormantSleepRoutine
            if (ai.ShouldBeDormantSleeping() && !ai.HasPendingFlee)
            {
                yield return ai.StartCoroutine(DormantSleepRoutine(ai));
                continue;
            }

            // A layout can change around a resident. Ease back to the nearest legal point,
            // while normal roaming and placement nudges are confined on every step.
            if (!ai.IsPointTraversable(ai.transform.position))
            {
                Vector3 safePos = ai.FindNearestTraversablePoint(ai.transform.position);
                if (ai.IsPointTraversable(safePos))
                {
                    while (!ai.IsPointTraversable(ai.transform.position) && ai.IsPointTraversable(safePos))
                    {
                        Vector3 next = Vector3.MoveTowards(ai.transform.position,
                            new Vector3(safePos.x, ai.transform.position.y, safePos.z), ai.WalkSpeed * Time.deltaTime);
                        ai.UpdateWaterStateAt(next, forceImmediate: true);
                        UpdateElevationAndBanking(ai, next, Vector3.zero);
                        ai.UpdateCurrentHexFromPosition();
                        yield return null;
                    }
                }
                else
                {
                    ai.PlayStationaryAnimation();
                    yield return new WaitForSeconds(0.25f);
                    continue;
                }
            }

            if (ai.TryConsumeFlee(out Vector3 target, out float speed))
            {
                yield return ai.StartCoroutine(MoveToTargetRoutine(ai, target, speed, ai.PickMoveClip(true)));
            }
            else if (ai.LocomotionType == AnimalLocomotionType.Flying)
            {
                yield return ai.StartCoroutine(FlyingBehaviorRoutine(ai));
            }
            else
            {
                yield return ai.StartCoroutine(GroundBehaviorRoutine(ai));
            }
        }
    }
}

