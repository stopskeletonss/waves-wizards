
using UnityEngine;
using TMPro;

public class AnvilStore : MonoBehaviour
{
    [Header("Anvil Store Settings")]
    public int upgradePrice = 3500;

    private Collider triggerCollider;
    private bool playerInTrigger = false;

    private StaffManager playerStaffManager;
    private GameObject player;
    private TMP_Text buyPromptText;

    void Start()
    {
        // Find child named "BuyBoundary" and get its collider
        Transform boundary = transform.Find("BuyBoundary");

        if (boundary != null)
        {
            triggerCollider = boundary.GetComponent<Collider>();

            if (triggerCollider == null || !triggerCollider.isTrigger)
                Debug.LogWarning("BuyBoundary exists but does not have a trigger collider.");
        }
        else
        {
            Debug.LogError("BuyBoundary child not found under AnvilShop.");
        }
    }

    void Update()
    {
        if (triggerCollider == null) return;

        // Detect player inside boundary
        if (!playerInTrigger)
        {
            GameObject potentialPlayer = GameObject.FindGameObjectWithTag("Player");

            if (potentialPlayer != null &&
                triggerCollider.bounds.Contains(potentialPlayer.transform.position))
            {
                player = potentialPlayer;
                playerStaffManager = player.GetComponent<StaffManager>();

                // Find TMP child with "BuyTMP" tag
                Transform[] children = player.GetComponentsInChildren<Transform>(true);

                foreach (Transform child in children)
                {
                    if (child.CompareTag("BuyTMP"))
                    {
                        buyPromptText = child.GetComponent<TMP_Text>();
                        break;
                    }
                }

                if (buyPromptText != null)
                {
                    buyPromptText.gameObject.SetActive(true);
                    buyPromptText.text = "Upgrade Staff: " + upgradePrice;
                }
                else
                {
                    Debug.LogWarning("BuyTMP text not found on player.");
                }

                playerInTrigger = true;
                Debug.Log("Player entered anvil area. Press E to upgrade staff.");
            }
        }
        else
        {
            // Check if player left boundary
            if (player == null ||
                !triggerCollider.bounds.Contains(player.transform.position))
            {
                playerInTrigger = false;
                player = null;
                playerStaffManager = null;

                if (buyPromptText != null)
                    buyPromptText.gameObject.SetActive(false);

                buyPromptText = null;

                Debug.Log("Player left anvil area.");
            }
        }

        // Handle staff upgrade
        if (playerInTrigger &&
            Input.GetKeyDown(KeyCode.E) &&
            playerStaffManager != null)
        {
            UpgradeStaff();
        }
    }

    private void UpgradeStaff()
    {
        PlayerController playerController = player.GetComponent<PlayerController>();

        if (playerController == null)
            return;

        // Check whether player has enough points
        if (playerController.GetCurrentPoints() < upgradePrice)
        {
            Debug.Log("Not enough points to upgrade staff.");
            return;
        }

        // Get currently equipped staff
        StaffController currentStaff = playerStaffManager.GetCurrentStaff();

        if (currentStaff == null)
        {
            Debug.LogWarning("No staff currently equipped.");
            return;
        }

        // Get upgraded version of the current staff
        GameObject upgradedStaff = currentStaff.upgradedStaff;

        if (upgradedStaff == null)
        {
            Debug.LogWarning("This staff does not have an upgraded version assigned.");
            return;
        }

        // Replace currently equipped staff with its upgraded version
        playerStaffManager.ReplaceActiveStaff(upgradedStaff);

        // Deduct upgrade cost
        playerController.SpendPoints(upgradePrice);

        Debug.Log("Staff successfully upgraded to " + upgradedStaff.name);
    }
}
