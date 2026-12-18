using UnityEngine;

/// <summary>
/// Manages a single flower with nectar.
/// Attach this to the "Flower" child object inside the FlowerBud prefab.
/// </summary>
public class Flower : MonoBehaviour
{
    [Tooltip("The colour when the flower is full of nectar")]
    public Color fullFlowerColor = new Color(1f, 0f, 0.3f);      // pink-red

    [Tooltip("The colour when the flower is empty")]
    public Color emptyFlowerColor = new Color(0.5f, 0f, 1f);     // purple

    [Tooltip("NEW FEATURE: colour of the golden bonus flower")]
    public Color goldenFlowerColor = new Color(1f, 0.8f, 0.1f);  // gold

    [Tooltip("NEW FEATURE: nectar from the golden flower counts this many times")]
    public float goldenMultiplier = 2f;

    /// <summary>True if this is the golden bonus flower of the current round.</summary>
    public bool IsGolden { get; private set; }

    /// <summary>
    /// The trigger collider at the centre of the flower.
    /// The bird drinks when its beak tip is inside this collider.
    /// </summary>
    [HideInInspector]
    public Collider nectarCollider;

    // The solid collider on the petals (the bird bumps into it)
    private Collider flowerCollider;

    // The petal material, so we can change its colour
    private Material flowerMaterial;

    /// <summary>
    /// A vector pointing straight out of the flower's opening.
    /// The agent uses it to learn to approach from the front.
    /// </summary>
    public Vector3 FlowerUpVector => nectarCollider.transform.up;

    /// <summary>
    /// The centre point of the nectar collider (the target for the beak).
    /// </summary>
    public Vector3 FlowerCenterPosition => nectarCollider.transform.position;

    /// <summary>
    /// The amount of nectar remaining: 1 = full, 0 = empty.
    /// </summary>
    public float NectarAmount { get; private set; }

    /// <summary>
    /// True if the flower still has nectar.
    /// </summary>
    public bool HasNectar => NectarAmount > 0f;

    /// <summary>
    /// Takes nectar from the flower.
    /// </summary>
    /// <param name="amount">How much nectar the bird tries to take</param>
    /// <returns>How much nectar the bird scores (doubled for the golden flower)</returns>
    public float Feed(float amount)
    {
        // The bird cannot take more nectar than the flower has
        float nectarTaken = Mathf.Clamp(amount, 0f, NectarAmount);
        NectarAmount -= amount;

        // The golden flower is worth more points (it still empties at the same speed)
        float nectarScored = IsGolden ? nectarTaken * goldenMultiplier : nectarTaken;

        if (NectarAmount <= 0f)
        {
            NectarAmount = 0f;

            // Turn off the colliders so the empty flower can no longer be fed from
            flowerCollider.gameObject.SetActive(false);
            nectarCollider.gameObject.SetActive(false);

            // Show that the flower is empty (and stop any golden glow)
            SetGlow(Color.black);
            flowerMaterial.SetColor("_BaseColor", emptyFlowerColor);
        }

        return nectarScored;
    }

    /// <summary>
    /// Refills the flower. Called at the start of every episode.
    /// </summary>
    public void ResetFlower()
    {
        NectarAmount = 1f;

        flowerCollider.gameObject.SetActive(true);
        nectarCollider.gameObject.SetActive(true);

        IsGolden = false;
        SetGlow(Color.black);
        flowerMaterial.SetColor("_BaseColor", fullFlowerColor);
    }

    /// <summary>
    /// NEW FEATURE: turns this flower into the golden bonus flower of the round.
    /// Call after ResetFlower(). The golden flower glows and gives double points.
    /// </summary>
    public void MakeGolden()
    {
        IsGolden = true;
        flowerMaterial.SetColor("_BaseColor", goldenFlowerColor);
        SetGlow(goldenFlowerColor * 1.5f);
    }

    /// <summary>Sets the emission (glow) colour of the petals; black = no glow.</summary>
    private void SetGlow(Color color)
    {
        if (color == Color.black)
        {
            flowerMaterial.DisableKeyword("_EMISSION");
        }
        else
        {
            flowerMaterial.EnableKeyword("_EMISSION");
        }
        flowerMaterial.SetColor("_EmissionColor", color);
    }

    /// <summary>
    /// Called once when the flower is created. Finds the material and the two colliders.
    /// </summary>
    private void Awake()
    {
        // .material (not .sharedMaterial) gives this flower its own copy,
        // so changing its colour does not change every other flower
        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
        flowerMaterial = meshRenderer.material;

        // Find the child colliders by name (names come from the prefab)
        flowerCollider = transform.Find("FlowerCollider").GetComponent<Collider>();
        nectarCollider = transform.Find("FlowerNectarCollider").GetComponent<Collider>();
    }
}
