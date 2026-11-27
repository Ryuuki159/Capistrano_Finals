using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

namespace Capistrano
{
    /// <summary>
    /// Rebakes the navmesh when the game starts with a CUSTOM build settings override
    /// (agentClimb 0.65 — 0.5 m stairs must be walkable by agents), so EVERY manual edit the
    /// user made to the scene (repositioned stairs, moved tiles/healthbar/anything) is
    /// respected by the navigation without needing a one-click rebuild (user report:
    /// agents used stale paths and got stuck on the final step).
    /// </summary>
    public class RuntimeNavMeshBaker : MonoBehaviour
    {
        private void Start()
        {
            GameObject stageGo = GameObject.Find("Stage");

            // STAIR RAMPS first (user granted liberty to edit the stairs): a continuous solid
            // slope per staircase — the Player, Skeletons AND the Healthbar traverse it, and
            // it bakes into the navmesh as one connected surface (no junction breaks).
            if (stageGo != null)
            {
                Transform st = stageGo.transform;
                BuildStairRamp(st, "Stairs1_1", "Stairs1_5", "Floor_MainHall", "Floor_LongHall");
                BuildStairRamp(st, "Stairs2_1", "Stairs2_5", "Floor_LongHall", "Floor_Upper");
            }

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0); // default Humanoid agent
            settings.agentClimb = 0.65f;
            settings.agentSlope = 50f;

            // collect every physics collider in the scene as bake geometry
            Bounds bounds = new Bounds();
            bool any = false;
            foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.isTrigger) continue;
                if (any) bounds.Encapsulate(c.bounds);
                else { bounds = c.bounds; any = true; }
            }
            bounds.Expand(4f);

            var sources = new List<NavMeshBuildSource>();
            var markup = new List<NavMeshBuildMarkup>();
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markup, sources);

            NavMesh.RemoveAllNavMeshData();
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data != null)
            {
                data.name = "RuntimeNavMesh";
                NavMesh.AddNavMeshData(data);
                Debug.Log($"[Capistrano][Runtime] NavMesh rebaked from the current layout ({sources.Count} sources, agentClimb 0.65).");

                // STAIR LINKS: agents stopped at the last step where the stairs met the
                // platform (user report, both staircases) — NavMeshLinks bridge the junctions
                // regardless of how the user repositioned the stairs.
                Transform st = stageGo.transform;
                BridgeStairs(st, "Stairs1_1", "Floor_MainHall");
                BridgeStairs(st, "Stairs1_5", "Floor_LongHall");
                BridgeStairs(st, "Stairs2_1", "Floor_LongHall");
                BridgeStairs(st, "Stairs2_5", "Floor_Upper");

                // CHAIN every consecutive step as well — guarantees a connected path between
                // floors even if the bake fails to merge the step/ramp polygons
                ChainStairLinks(st, "Stairs1_", 5, "Floor_MainHall", "Floor_LongHall");
                ChainStairLinks(st, "Stairs2_", 5, "Floor_LongHall", "Floor_Upper");
            }
            else
            {
                Debug.LogWarning("[Capistrano][Runtime] NavMesh rebake failed — enemies will use fallback movement.");
            }
        }

        /// <summary>
        /// Builds a solid RAMP spanning a whole staircase (from the base floor's surface to the
        /// platform's surface) — the Player, Skeletons and the Healthbar all walk up one
        /// continuous slope, and the ramp collider is included in the navmesh bake, so there
        /// are no junction breaks. The user's visible steps stay untouched beneath it.
        /// </summary>
        private static void BuildStairRamp(Transform stage, string firstName, string lastName, string fromFloorName, string toFloorName)
        {
            Transform firstStep = FindByName(stage, firstName);
            Transform lastStep = FindByName(stage, lastName);
            Transform fromFloor = FindByName(stage, fromFloorName);
            Transform toFloor = FindByName(stage, toFloorName);
            if (firstStep == null || lastStep == null || fromFloor == null || toFloor == null)
            {
                Debug.Log($"[Capistrano][Runtime] stair ramp skipped ({firstName}/{lastName}/{fromFloorName}/{toFloorName} not found).");
                return;
            }

            Collider fromCol = fromFloor.GetComponentInChildren<Collider>();
            Collider toCol = toFloor.GetComponentInChildren<Collider>();
            Collider firstCol = firstStep.GetComponentInChildren<Collider>();
            Collider lastCol = lastStep.GetComponentInChildren<Collider>();
            if (fromCol == null || toCol == null || firstCol == null || lastCol == null) return;

            float floorTop = fromCol.bounds.max.y;
            float platformTop = toCol.bounds.max.y;

            Vector3 s = new Vector3(firstCol.bounds.center.x, floorTop, firstCol.bounds.center.z);
            Vector3 climb = lastCol.bounds.center - firstCol.bounds.center;
            climb.y = 0f;
            if (climb.sqrMagnitude < 0.001f) return;
            climb.Normalize();
            Vector3 e = new Vector3(lastCol.bounds.center.x, platformTop, lastCol.bounds.center.z) + climb * 0.5f;

            Vector3 mid = (s + e) / 2f;
            Vector3 delta = e - s;
            float horizDist = new Vector3(delta.x, 0f, delta.z).magnitude;
            float length = delta.magnitude;
            float pitch = Mathf.Atan2(delta.y, horizDist) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.LookRotation(new Vector3(delta.x, 0f, delta.z).normalized) * Quaternion.Euler(-pitch, 0f, 0f);

            float width = Mathf.Max(firstCol.bounds.size.x, firstCol.bounds.size.z, 2f);

            GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "StairRamp_" + firstName;
            ramp.transform.position = mid + Vector3.up * 0.1f;
            ramp.transform.rotation = rot;
            ramp.transform.localScale = new Vector3(width, 0.35f, length + 0.7f);

            Renderer stepRenderer = firstStep.GetComponentInChildren<Renderer>();
            if (stepRenderer != null) ramp.GetComponent<Renderer>().sharedMaterial = stepRenderer.sharedMaterial;

            Debug.Log($"[Capistrano][Runtime] stair ramp built: {firstName} → {lastName} (pitch {pitch:0}°, length {length:0.0} m)");
        }

        /// <summary>Adds an invisible NavMeshLink from a step's top to the platform it leads to
        /// (found by name anywhere under the stage — the user may have repositioned them).
        /// BOTH endpoints are SNAPPED to real navmesh positions — an endpoint floating off the
        /// baked surface made agents stop at the junction (user report, ImageRef/13).</summary>
        private static void BridgeStairs(Transform stage, string stepName, string floorName)
        {
            Transform step = FindByName(stage, stepName);
            Transform floor = FindByName(stage, floorName);
            if (step == null || floor == null)
            {
                Debug.Log($"[Capistrano][Runtime] stair link skipped ({stepName} / {floorName} not found).");
                return;
            }

            Collider stepCol = step.GetComponentInChildren<Collider>();
            Collider floorCol = floor.GetComponentInChildren<Collider>();
            if (stepCol == null || floorCol == null) return;

            Bounds sb = stepCol.bounds;
            Bounds fb = floorCol.bounds;

            Vector3 start = sb.center + Vector3.up * sb.extents.y; // top center of the step
            Vector3 end = new Vector3(
                Mathf.Clamp(start.x, fb.min.x, fb.max.x),
                fb.max.y,
                Mathf.Clamp(start.z, fb.min.z, fb.max.z)); // nearest point on the platform top

            // SNAP both endpoints onto the actual navmesh polygons (1.5 m radius — the
            // working configuration from v51; tighter snapping broke the traversal)
            if (NavMesh.SamplePosition(start, out NavMeshHit startHit, 1.5f, NavMesh.AllAreas))
                start = startHit.position;
            if (NavMesh.SamplePosition(end, out NavMeshHit endHit, 1.5f, NavMesh.AllAreas))
                end = endHit.position;

            GameObject go = new GameObject("StairLink_" + stepName);
            NavMeshLink link = go.AddComponent<NavMeshLink>();
            link.startPoint = start;
            link.endPoint = end;
            link.width = 2f;
            link.bidirectional = true;
            Debug.Log($"[Capistrano][Runtime] stair link added: {stepName} → {floorName} (snapped)");
        }

        private static Transform FindByName(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform result = FindByName(parent.GetChild(i), name);
                if (result != null) return result;
            }
            return null;
        }

        /// <summary>Chains NavMeshLinks: from-floor → step 1 → step 2 → … → to-floor. Each link
        /// connects consecutive walkable surfaces, so a connected path between floors ALWAYS
        /// exists for the agents (user report: agents stopped at floor transitions).</summary>
        private static void ChainStairLinks(Transform stage, string stepPrefix, int steps, string fromFloorName, string toFloorName)
        {
            Transform fromFloor = FindByName(stage, fromFloorName);
            Transform toFloor = FindByName(stage, toFloorName);
            if (fromFloor == null || toFloor == null) { Debug.Log($"[Capistrano][Runtime] stair chain skipped ({fromFloorName}/{toFloorName} not found)."); return; }

            Vector3 prev = FloorTopCenter(fromFloor);
            for (int i = 1; i <= steps; i++)
            {
                Transform step = FindByName(stage, stepPrefix + i);
                if (step == null) { Debug.Log($"[Capistrano][Runtime] stair chain: step {stepPrefix}{i} not found — skipped."); continue; }

                Collider col = step.GetComponentInChildren<Collider>();
                if (col == null) continue;

                Vector3 top = col.bounds.center + Vector3.up * col.bounds.extents.y;
                AddLink(prev, top, $"link_{stepPrefix}{i}");
                prev = top;
            }

            AddLink(prev, FloorTopCenter(toFloor), "link_to_" + toFloorName);
            Debug.Log($"[Capistrano][Runtime] stair chain complete: {fromFloorName} → {steps} steps → {toFloorName}");
        }

        private static Vector3 FloorTopCenter(Transform floor)
        {
            Collider col = floor.GetComponentInChildren<Collider>();
            if (col == null) return floor.position;
            Bounds b = col.bounds;
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        private static void AddLink(Vector3 start, Vector3 end, string name)
        {
            // 1.5 m snap radius — this is the WORKING configuration (v51): a tighter snap
            // pulled endpoints onto same-island polygons and broke cross-floor traversal
            if (NavMesh.SamplePosition(start, out NavMeshHit s, 1.5f, NavMesh.AllAreas)) start = s.position;
            if (NavMesh.SamplePosition(end, out NavMeshHit e, 1.5f, NavMesh.AllAreas)) end = e.position;

            GameObject go = new GameObject("NavLink_" + name);
            NavMeshLink link = go.AddComponent<NavMeshLink>();
            link.startPoint = start;
            link.endPoint = end;
            link.width = 1.5f;
            link.bidirectional = true;
        }
    }
}
