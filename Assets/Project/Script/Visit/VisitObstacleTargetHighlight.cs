using UnityEngine;

/// <summary>
/// Hexagon outline drawn on the tile under a dragged obstacle card.
/// Owns its LineRenderer and material; call Dispose when the hand is destroyed.
/// </summary>
public sealed class VisitObstacleTargetHighlight : System.IDisposable
{
    private const int CornerCount = 6;
    private const float Width = 0.1f;

    private readonly Shader preferredShader;
    private LineRenderer line;
    private Material material;

    public VisitObstacleTargetHighlight(Shader preferredShader)
    {
        this.preferredShader = preferredShader;
    }

    public void Show(GameObject tile, Color color)
    {
        if (tile == null || !EnsureCreated())
        {
            Hide();
            return;
        }

        var (topY, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
        Vector3 center = tile.transform.position;
        center.y = topY + 0.08f;
        float radius = HexMetrics.OuterRadius * 0.88f;
        for (int i = 0; i <= CornerCount; i++)
        {
            float angle = (30f + i * 60f) * Mathf.Deg2Rad;
            line.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }

        material.color = color;
        line.startColor = line.endColor = color;
        line.enabled = true;
    }

    public void Hide()
    {
        if (line != null) line.enabled = false;
    }

    public void Dispose()
    {
        if (line != null) Object.Destroy(line.gameObject);
        if (material != null) Object.Destroy(material);
        line = null;
        material = null;
    }

    private bool EnsureCreated()
    {
        if (line != null) return true;

        // A serialized shader keeps the highlight in player builds, where shaders reached only
        // through Shader.Find can be stripped.
        Shader shader = preferredShader;
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null)
        {
            Debug.LogError("[LumiWorld Visit] No shader for the obstacle target highlight. " +
                           "Assign one on VisitObstacleHandController.");
            return false;
        }

        // Render queue 3000 draws the ring over the tile surface.
        material = new Material(shader) { name = "VisitObstacleTargetHighlight", renderQueue = 3000 };
        var ring = new GameObject("VisitObstacleTargetHighlight", typeof(LineRenderer));
        line = ring.GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = false;
        line.positionCount = CornerCount + 1;
        line.startWidth = line.endWidth = Width;
        line.numCapVertices = 2;
        line.numCornerVertices = 2;
        line.sharedMaterial = material;
        line.sortingOrder = 20;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return true;
    }
}
