using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages all the flower plants and flowers on one island.
/// Attach this to the root of the FloatingIsland prefab.
/// </summary>
public class FlowerArea : MonoBehaviour
{
    /// <summary>
    /// The approximate diameter of the island, in metres.
    /// The agent divides distances by this to keep observations between 0 and 1.
    /// </summary>
    public const float AreaDiameter = 20f;

    // All flower plants on this island (objects tagged "flower_plant")
    private List<GameObject> flowerPlants;

    // Lookup table: nectar collider -> the Flower it belongs to.
    // When the beak touches a collider, this tells us which flower it is.
    private Dictionary<Collider, Flower> nectarFlowerDictionary;

    /// <summary>
    /// All flowers on this island.
    /// </summary>
    public List<Flower> Flowers { get; private set; }

    /// <summary>
    /// Resets all flowers and gives each plant a new random rotation.
    /// Called at the start of every episode, so the agent cannot simply
    /// memorise flower positions; it must actually look for them.
    /// </summary>
    public void ResetFlowers()
    {
        foreach (GameObject flowerPlant in flowerPlants)
        {
            // Small tilt on x and z, any direction on y
            float xRotation = Random.Range(-5f, 5f);
            float yRotation = Random.Range(-180f, 180f);
            float zRotation = Random.Range(-5f, 5f);
            flowerPlant.transform.localRotation = Quaternion.Euler(xRotation, yRotation, zRotation);
        }

        foreach (Flower flower in Flowers)
        {
            flower.ResetFlower();
        }
    }

    /// <summary>
    /// Returns the Flower that a nectar collider belongs to.
    /// </summary>
    public Flower GetFlowerFromNectar(Collider collider)
    {
        return nectarFlowerDictionary[collider];
    }

    private void Awake()
    {
        flowerPlants = new List<GameObject>();
        nectarFlowerDictionary = new Dictionary<Collider, Flower>();
        Flowers = new List<Flower>();
    }

    private void Start()
    {
        // Search the whole island for plants and flowers
        FindChildFlowers(transform);
    }

    /// <summary>
    /// Recursively searches all children of a parent transform
    /// for flower plants and flowers.
    /// </summary>
    private void FindChildFlowers(Transform parent)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);

            if (child.CompareTag("flower_plant"))
            {
                // A flower plant: remember it, then search inside it for flowers
                flowerPlants.Add(child.gameObject);
                FindChildFlowers(child);
            }
            else
            {
                Flower flower = child.GetComponent<Flower>();
                if (flower != null)
                {
                    // A flower: remember it and its nectar collider
                    Flowers.Add(flower);
                    nectarFlowerDictionary.Add(flower.nectarCollider, flower);
                    // Flowers have no flowers inside them, so stop here
                }
                else
                {
                    // Something else (e.g. a cluster): keep searching inside it
                    FindChildFlowers(child);
                }
            }
        }
    }

    /// <summary>
    /// NEW FEATURE: picks one random flower to be the golden bonus flower.
    /// Used by the game only (training never calls it).
    /// </summary>
    public Flower PickGoldenFlower()
    {
        if (Flowers == null || Flowers.Count == 0) return null;
        Flower golden = Flowers[UnityEngine.Random.Range(0, Flowers.Count)];
        golden.MakeGolden();
        return golden;
    }
}
