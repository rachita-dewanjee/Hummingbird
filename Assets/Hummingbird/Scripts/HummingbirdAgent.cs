using UnityEngine;
using UnityEngine.InputSystem;      // New Input System (keyboard for Heuristic)
using Unity.MLAgents;               // Agent base class
using Unity.MLAgents.Actuators;     // ActionBuffers (actions)
using Unity.MLAgents.Sensors;       // VectorSensor (observations)
using Unity.MLAgents.Policies;      // BehaviorParameters (to detect the human player)

/// <summary>
/// A hummingbird Machine Learning Agent.
/// Attach this to the root of the Hummingbird prefab.
/// </summary>
public class HummingbirdAgent : Agent
{
    // ------------------------------------------------------------------
    // Settings (visible in the Inspector)
    // ------------------------------------------------------------------

    [Tooltip("Force to apply when moving")]
    public float moveForce = 2f;

    [Header("Human player controls (keyboard only)")]
    [Tooltip("Fraction of full force used by the keyboard (1 = same as the AI)")]
    [Range(0.05f, 1f)] public float humanMoveScale = 0.4f;
    [Tooltip("Fraction of full turn speed used by the arrow keys")]
    [Range(0.05f, 1f)] public float humanTurnScale = 0.5f;
    [Tooltip("Movement fraction while Shift is held (precision mode)")]
    [Range(0.05f, 1f)] public float humanPrecisionMoveScale = 0.15f;
    [Tooltip("Turn fraction while Shift is held (precision mode)")]
    [Range(0.05f, 1f)] public float humanPrecisionTurnScale = 0.25f;

    [Header("Human player assists (game only, never used by the AI)")]
    [Tooltip("Beak tolerance for the human player (the AI uses 0.008)")]
    public float humanBeakTipRadius = 0.04f;
    [Tooltip("How quickly the bird stops when no movement key is pressed (0 = drift, 1 = instant stop)")]
    [Range(0f, 1f)] public float humanBrake = 0.15f;
    [Tooltip("Hold Space: fly automatically to the nearest flower that still has nectar")]
    public bool enableFlowerAssist = true;
    [Tooltip("Force used by the Space-bar flower assist")]
    public float assistForce = 1.5f;
    [Tooltip("Turn speed of the Space-bar flower assist (degrees per second)")]
    public float assistTurnSpeed = 120f;

    [Tooltip("Speed to pitch up or down (degrees per second)")]
    public float pitchSpeed = 100f;

    [Tooltip("Speed to rotate around the up axis (degrees per second)")]
    public float yawSpeed = 100f;

    [Tooltip("Transform at the tip of the beak")]
    public Transform beakTip;

    [Tooltip("The agent's camera")]
    public Camera agentCamera;

    [Tooltip("Whether this is training mode or gameplay mode")]
    public bool trainingMode;

    // ------------------------------------------------------------------
    // Private state
    // ------------------------------------------------------------------

    // The rigidbody of the agent (physics)
    private Rigidbody rb;

    // The flower area (island) the agent is in
    private FlowerArea flowerArea;

    // The nearest flower that still has nectar
    private Flower nearestFlower;

    // Smoothed rotation changes, so the bird turns smoothly instead of jerking
    private float smoothPitchChange = 0f;
    private float smoothYawChange = 0f;

    // Maximum angle the bird can pitch up or down
    private const float MaxPitchAngle = 80f;

    // Maximum distance from the beak tip to accept a nectar collision
    private const float BeakTipRadius = 0.008f;

    // Whether the agent is frozen (used by the game before/after a round)
    private bool frozen = false;

    // Behavior Parameters of this bird (used to detect the human player)
    private BehaviorParameters behaviorParameters;

    /// <summary>True for the keyboard-controlled bird in the game (not in training).</summary>
    public bool IsHumanPlayer =>
        !trainingMode && behaviorParameters != null &&
        behaviorParameters.BehaviorType == BehaviorType.HeuristicOnly;

    /// <summary>
    /// The amount of nectar the agent has obtained this episode.
    /// </summary>
    public float NectarObtained { get; private set; }

    // ==================================================================
    // PART A: YOU WRITE THESE METHODS (core of the RL agent)
    // ==================================================================

    /// <summary>
    /// A1. Called once when the agent is first created.
    /// </summary>
    public override void Initialize()
    {
        rb = GetComponent<Rigidbody>();
        flowerArea = GetComponentInParent<FlowerArea>();
        behaviorParameters = GetComponent<BehaviorParameters>();

        // In the game, episodes never time out; in training they do
        if (!trainingMode) MaxStep = 0;
    }

    /// <summary>
    /// A2. Called at the start of every episode.
    /// </summary>
    public override void OnEpisodeBegin()
    {
        if (trainingMode)
        {
            // Only one bird per area during training, so it may reset the flowers
            flowerArea.ResetFlowers();
        }

        NectarObtained = 0f;

        // Stop any movement left over from the previous episode
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        // During training, sometimes start right in front of a flower
        // (helps the random beginner bird find nectar at all: sparse-reward fix).
        //
        // IMPROVEMENT (curriculum learning): the probability comes from the
        // trainer's config ("front_of_flower_probability"). The curriculum starts
        // at 1.0 (always near a flower = easy) and lowers it as the bird improves.
        // Without a curriculum the default is 0.5, exactly as in the baseline run.
        bool inFrontOfFlower = true;
        if (trainingMode)
        {
            float frontProbability = Academy.Instance.EnvironmentParameters
                .GetWithDefault("front_of_flower_probability", 0.5f);
            inFrontOfFlower = Random.value < frontProbability;
        }

        MoveToSafeRandomPosition(inFrontOfFlower);
        UpdateNearestFlower();
    }

    /// <summary>
    /// A3. What the agent "sees": 10 numbers every decision.
    /// </summary>
    public override void CollectObservations(VectorSensor sensor)
    {
        // If there is no flower left, send 10 zeros (the size must always be 10)
        if (nearestFlower == null)
        {
            sensor.AddObservation(new float[10]);
            return;
        }

        // (4) The bird's own rotation, as a quaternion
        sensor.AddObservation(transform.localRotation.normalized);

        // Vector from the beak tip to the flower
        Vector3 toFlower = nearestFlower.FlowerCenterPosition - beakTip.position;

        // (3) Direction to the flower (length 1)
        sensor.AddObservation(toFlower.normalized);

        // (1) Is the beak in front of the flower's opening? (+1 = directly in front)
        sensor.AddObservation(Vector3.Dot(toFlower.normalized, -nearestFlower.FlowerUpVector.normalized));

        // (1) Is the beak pointing at the flower? (+1 = pointing straight in)
        sensor.AddObservation(Vector3.Dot(beakTip.forward.normalized, -nearestFlower.FlowerUpVector.normalized));

        // (1) Distance to the flower, scaled to about 0-1
        sensor.AddObservation(toFlower.magnitude / FlowerArea.AreaDiameter);

        // Total: 4 + 3 + 1 + 1 + 1 = 10 observations
    }

    /// <summary>
    /// A4. Turns the neural network's 5 output numbers into movement.
    /// actions.ContinuousActions:
    ///   [0] move x   [1] move y   [2] move z   [3] pitch change   [4] yaw change
    /// Each value is between -1 and +1.
    /// </summary>
    public override void OnActionReceived(ActionBuffers actions)
    {
        if (frozen) return;

        // Movement: actions 0-2 form a direction to push the bird
        Vector3 move = new Vector3(actions.ContinuousActions[0],
                                   actions.ContinuousActions[1],
                                   actions.ContinuousActions[2]);
        rb.AddForce(move * moveForce);

        // Rotation: current angles
        Vector3 rotationVector = transform.rotation.eulerAngles;

        // Requested changes in pitch and yaw
        float pitchChange = actions.ContinuousActions[3];
        float yawChange = actions.ContinuousActions[4];

        // Smooth the changes so the bird does not jerk
        smoothPitchChange = Mathf.MoveTowards(smoothPitchChange, pitchChange, 2f * Time.fixedDeltaTime);
        smoothYawChange = Mathf.MoveTowards(smoothYawChange, yawChange, 2f * Time.fixedDeltaTime);

        // New pitch, limited so the bird cannot flip upside down
        float pitch = rotationVector.x + smoothPitchChange * Time.fixedDeltaTime * pitchSpeed;
        if (pitch > 180f) pitch -= 360f;
        pitch = Mathf.Clamp(pitch, -MaxPitchAngle, MaxPitchAngle);

        // New yaw
        float yaw = rotationVector.y + smoothYawChange * Time.fixedDeltaTime * yawSpeed;

        // Apply (roll is always 0)
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    /// <summary>
    /// A5. Lets a human fly the bird with the keyboard
    /// (Behavior Type = Heuristic Only). Produces the same 5 actions.
    /// </summary>
    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        Vector3 forward = Vector3.zero;
        Vector3 left = Vector3.zero;
        Vector3 up = Vector3.zero;
        float pitch = 0f;
        float yaw = 0f;

        // W/S forward/back, A/D left/right, E/C up/down
        if (DemoInput.IsPressed(keyboard, Key.W)) forward = transform.forward;
        else if (DemoInput.IsPressed(keyboard, Key.S)) forward = -transform.forward;

        if (DemoInput.IsPressed(keyboard, Key.A)) left = -transform.right;
        else if (DemoInput.IsPressed(keyboard, Key.D)) left = transform.right;

        if (DemoInput.IsPressed(keyboard, Key.E)) up = transform.up;
        else if (DemoInput.IsPressed(keyboard, Key.C)) up = -transform.up;

        // Arrow keys: pitch and turn
        if (DemoInput.IsPressed(keyboard, Key.UpArrow)) pitch = 1f;
        else if (DemoInput.IsPressed(keyboard, Key.DownArrow)) pitch = -1f;

        if (DemoInput.IsPressed(keyboard, Key.LeftArrow)) yaw = -1f;
        else if (DemoInput.IsPressed(keyboard, Key.RightArrow)) yaw = 1f;

        // Gentler controls for a human player (the AI is not affected: it never
        // uses Heuristic). Hold Shift for precision mode, to steer the beak
        // into the centre of a flower.
        bool precision = DemoInput.IsPressed(keyboard, Key.LeftShift) || DemoInput.IsPressed(keyboard, Key.RightShift);
        float moveScale = precision ? humanPrecisionMoveScale : humanMoveScale;
        float turnScale = precision ? humanPrecisionTurnScale : humanTurnScale;

        Vector3 combined = (forward + left + up).normalized * moveScale;

        var continuousActions = actionsOut.ContinuousActions;
        continuousActions[0] = combined.x;
        continuousActions[1] = combined.y;
        continuousActions[2] = combined.z;
        continuousActions[3] = pitch * turnScale;
        continuousActions[4] = yaw * turnScale;
    }

    /// <summary>
    /// A6. Rewards: called when the beak enters or stays in a trigger collider.
    /// </summary>
    private void TriggerEnterOrStay(Collider collider)
    {
        // The human player drinks through HumanDrink() instead (see FixedUpdate)
        if (IsHumanPlayer) return;

        if (collider.CompareTag("nectar"))
        {
            // Only count it if the BEAK TIP is touching the nectar (not a wing)
            Vector3 closestPointToBeakTip = collider.ClosestPoint(beakTip.position);

            float allowedDistance = IsHumanPlayer ? humanBeakTipRadius : BeakTipRadius;
            if (Vector3.Distance(beakTip.position, closestPointToBeakTip) < allowedDistance)
            {
                Flower flower = flowerArea.GetFlowerFromNectar(collider);

                // Drink a little nectar each physics step
                float nectarReceived = flower.Feed(0.01f);
                NectarObtained += nectarReceived;

                if (trainingMode)
                {
                    // Bonus for facing straight into the flower
                    float bonus = 0.02f * Mathf.Clamp01(
                        Vector3.Dot(transform.forward.normalized, -nearestFlower.FlowerUpVector.normalized));
                    AddReward(0.01f + bonus);
                }

                // If the flower is now empty, find the next one
                if (!flower.HasNectar)
                {
                    UpdateNearestFlower();
                }
            }
        }
    }

    /// <summary>
    /// A7. Penalty: called when the bird hits a solid collider.
    /// </summary>
    private void OnCollisionEnter(Collision collision)
    {
        if (trainingMode && collision.collider.CompareTag("boundary"))
        {
            // Hitting the edge of the island is bad
            AddReward(-0.5f);
        }
    }

    // ==================================================================
    // PART B: HELPER METHODS (already written; read them)
    // ==================================================================

    private void OnTriggerEnter(Collider other) => TriggerEnterOrStay(other);

    private void OnTriggerStay(Collider other) => TriggerEnterOrStay(other);

    /// <summary>
    /// Stops the agent from moving and acting (used by the game).
    /// </summary>
    public void FreezeAgent()
    {
        Debug.Assert(trainingMode == false, "Freeze/Unfreeze not supported in training");
        frozen = true;
        rb.Sleep();
    }

    /// <summary>
    /// Lets the agent move and act again (used by the game).
    /// </summary>
    public void UnfreezeAgent()
    {
        Debug.Assert(trainingMode == false, "Freeze/Unfreeze not supported in training");
        frozen = false;
        rb.WakeUp();
    }

    /// <summary>
    /// Moves the agent to a random position that does not overlap anything.
    /// If inFrontOfFlower is true, it starts right in front of a flower
    /// (an easy start that helps early training find nectar at all).
    /// </summary>
    private void MoveToSafeRandomPosition(bool inFrontOfFlower)
    {
        bool safePositionFound = false;
        int attemptsRemaining = 100;
        Vector3 potentialPosition = Vector3.zero;
        Quaternion potentialRotation = Quaternion.identity;

        while (!safePositionFound && attemptsRemaining > 0)
        {
            attemptsRemaining--;

            if (inFrontOfFlower)
            {
                // Pick a random flower and start 10-20 cm in front of it, facing it
                Flower randomFlower = flowerArea.Flowers[Random.Range(0, flowerArea.Flowers.Count)];
                float distanceFromFlower = Random.Range(0.1f, 0.2f);
                potentialPosition = randomFlower.transform.position + randomFlower.FlowerUpVector * distanceFromFlower;

                Vector3 toFlower = randomFlower.FlowerCenterPosition - potentialPosition;
                potentialRotation = Quaternion.LookRotation(toFlower, Vector3.up);
            }
            else
            {
                // Random height, distance and direction from the island centre
                float height = Random.Range(1.2f, 2.5f);
                float radius = Random.Range(2f, 7f);
                Quaternion direction = Quaternion.Euler(0f, Random.Range(-180f, 180f), 0f);
                potentialPosition = flowerArea.transform.position + Vector3.up * height + direction * Vector3.forward * radius;

                // Random starting orientation
                float pitch = Random.Range(-60f, 60f);
                float yaw = Random.Range(-180f, 180f);
                potentialRotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            // Safe if a small sphere at that position touches no collider
            Collider[] colliders = Physics.OverlapSphere(potentialPosition, 0.05f);
            safePositionFound = colliders.Length == 0;
        }

        Debug.Assert(safePositionFound, "Could not find a safe position to spawn");

        transform.position = potentialPosition;
        transform.rotation = potentialRotation;
    }

    /// <summary>
    /// Finds the nearest flower that still has nectar.
    /// </summary>
    private void UpdateNearestFlower()
    {
        foreach (Flower flower in flowerArea.Flowers)
        {
            if (nearestFlower == null && flower.HasNectar)
            {
                nearestFlower = flower;
            }
            else if (flower.HasNectar)
            {
                float distanceToFlower = Vector3.Distance(flower.transform.position, beakTip.position);
                float distanceToCurrentNearest = Vector3.Distance(nearestFlower.transform.position, beakTip.position);

                if (!nearestFlower.HasNectar || distanceToFlower < distanceToCurrentNearest)
                {
                    nearestFlower = flower;
                }
            }
        }
    }

    /// <summary>
    /// Draws a green line from the beak to the target flower (Scene view only).
    /// Very useful for checking that the agent targets the right flower.
    /// </summary>
    private void Update()
    {
        if (nearestFlower != null)
        {
            Debug.DrawLine(beakTip.position, nearestFlower.FlowerCenterPosition, Color.green);
        }
    }

    /// <summary>
    /// If another bird emptied our target flower, pick a new one.
    /// </summary>
    private void FixedUpdate()
    {
        if (nearestFlower != null && !nearestFlower.HasNectar)
        {
            UpdateNearestFlower();
        }

        if (IsHumanPlayer && !frozen)
        {
            ApplyHumanAssists();
            HumanDrink();
        }
    }

    /// <summary>
    /// Wider beak tolerance for the human player: drink whenever the beak tip is
    /// within humanBeakTipRadius of a flower's nectar, even if the bird's body is
    /// not inside the nectar trigger (the petals often stop it from getting that close).
    /// </summary>
    private void HumanDrink()
    {
        Flower flower = FindNearestFlowerWithNectar();
        if (flower == null) return;

        Vector3 closestPoint = flower.nectarCollider.ClosestPoint(beakTip.position);
        if (Vector3.Distance(beakTip.position, closestPoint) < humanBeakTipRadius)
        {
            NectarObtained += flower.Feed(0.01f);
            if (!flower.HasNectar)
            {
                UpdateNearestFlower();
            }
        }
    }

    /// <summary>
    /// Game-only helpers that make the keyboard bird easier to control.
    /// 1. Brake: when no movement key is pressed the bird slows down quickly
    ///    instead of drifting past the flower.
    /// 2. Flower assist: while Space is held, the bird turns towards the
    ///    nearest flower that still has nectar and flies its beak into it.
    /// </summary>
    private void ApplyHumanAssists()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        bool moving = DemoInput.IsPressed(keyboard, Key.W) || DemoInput.IsPressed(keyboard, Key.S) ||
                      DemoInput.IsPressed(keyboard, Key.A) || DemoInput.IsPressed(keyboard, Key.D) ||
                      DemoInput.IsPressed(keyboard, Key.E) || DemoInput.IsPressed(keyboard, Key.C);

        if (enableFlowerAssist && DemoInput.IsPressed(keyboard, Key.Space))
        {
            Flower target = FindNearestFlowerWithNectar();
            if (target == null) return;

            // Approach in two stages so the bird does not push into the petals:
            // first fly to a point in front of the flower's opening, then, once the
            // beak is inside a narrow cone in front of the opening, straight into the centre
            Vector3 center = target.FlowerCenterPosition;
            Vector3 flowerUp = target.FlowerUpVector;
            Vector3 fromCenter = beakTip.position - center;
            float along = Vector3.Dot(fromCenter, flowerUp);
            float sideways = (fromCenter - flowerUp * along).magnitude;
            bool linedUp = along > 0f && sideways < along * 0.5f + 0.015f;
            Vector3 goal = linedUp ? center : center + flowerUp * 0.15f;
            Vector3 toGoal = goal - beakTip.position;

            // Turn smoothly to face the flower (no roll)
            Vector3 lookDirection = target.FlowerCenterPosition - transform.position;
            if (lookDirection.sqrMagnitude > 0.0001f)
            {
                Quaternion wanted = Quaternion.LookRotation(lookDirection, Vector3.up);
                Quaternion turned = Quaternion.RotateTowards(rb.rotation, wanted, assistTurnSpeed * Time.fixedDeltaTime);
                Vector3 euler = turned.eulerAngles;
                euler.z = 0f;
                rb.MoveRotation(Quaternion.Euler(euler));
            }

            // Slow down near the goal so the bird does not overshoot
            float speedFactor = Mathf.Clamp01(toGoal.magnitude / 0.5f);
            rb.linearVelocity *= 0.9f;
            rb.AddForce(toGoal.normalized * assistForce * Mathf.Max(speedFactor, 0.2f));
        }
        else if (!moving)
        {
            // Brake: lose a fraction of the speed every physics step
            rb.linearVelocity *= 1f - humanBrake;
        }
    }

    /// <summary>Nearest flower (to the beak) that still has nectar, or null.</summary>
    private Flower FindNearestFlowerWithNectar()
    {
        Flower best = null;
        float bestDistance = float.MaxValue;
        foreach (Flower flower in flowerArea.Flowers)
        {
            if (!flower.HasNectar) continue;
            float distance = Vector3.Distance(flower.FlowerCenterPosition, beakTip.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = flower;
            }
        }
        return best;
    }
}
