using Unity.Netcode;
using UnityEngine;
using System.Collections;

// only allow one PlayerStatus component per GameObject
[DisallowMultipleComponent]

public class PlayerStatus : NetworkBehaviour
{
    [Header("Health")]
    [SerializeField] public float maxHP = 100f;

    public NetworkVariable<float> CurrentHP =
        new NetworkVariable<float>(
            100f, 
            NetworkVariableReadPermission.Everyone, 
            NetworkVariableWritePermission.Server
        );

    [Header("Character")]
    public NetworkVariable<CharacterType> Character =
        new NetworkVariable<CharacterType>(
            CharacterType.Unassigned,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );


    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            CurrentHP.Value = maxHP; // initialize health to max
            CharacterAssignmentManager.Instance.AssignCharacter(OwnerClientId); // assign character to the player

            StartCoroutine(PositionAtSpawn());
        }

        // event listeners for character assignment and health changes
        Character.OnValueChanged += OnCharacterChanged;
        CurrentHP.OnValueChanged += OnHealthChanged;

        // debugging
        Debug.Log("Player spawned.\nCharacter: " + Character.Value + "\nHealth: " + CurrentHP.Value);
    }

    // positions the player at their dedicated spawn point based on their character
    private IEnumerator PositionAtSpawn()
    {
        // variables used to wait for character assignments
        float elapsed = 0f;
        float timeout = 10f;

        // wait for the player to spawn before positioning them
        while (elapsed < timeout)
        {
            if (Character.Value != CharacterType.Unassigned)
            {
                CharacterSpawnManager spawnManager =
                    FindFirstObjectByType<CharacterSpawnManager>();

                if (spawnManager != null)
                {
                    if (NetworkManager.Singleton.ConnectedClients.TryGetValue(
                        OwnerClientId, out NetworkClient client))
                    {
                        if (spawnManager.PositionPlayer(client))
                        {
                            yield break; // position successfully sent
                        }
                    }
                }
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        Debug.LogWarning($"Failed to position player {OwnerClientId} at spawn.");
    }


    public override void OnNetworkDespawn()
    {
        // remove revent listeners if the player object is removed (player disconnected)
        Character.OnValueChanged -= OnCharacterChanged;
        CurrentHP.OnValueChanged -= OnHealthChanged;

        base.OnNetworkDespawn();

    }


    public void TakeDamage(float damageAmount)
    {
        ApplyDamageServerRpc(damageAmount);
    }


    // sets the spawn position for the player
    [ClientRpc]
    public void SetSpawnPositionClientRpc(Vector3 position, Quaternion rotation, ClientRpcParams clientRpcParams = default)
    {
        // only allow position to be set for this player
        if (!IsOwner)
            return;

        Rigidbody rb = GetComponent<Rigidbody>(); // get the rigidbody

        // set the position of the rigidbody
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            rb.position = position;
            rb.rotation = rotation;
        }
        else
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        FirstPersonController controller = GetComponent<FirstPersonController>(); // get the first person controller

        if (controller != null)
            controller.SetSpawnRotation(rotation); // set the rotation
    }


    [ServerRpc(RequireOwnership = false)] // allows other objects (enemies) to request damage to this player's object
    private void ApplyDamageServerRpc(float damageAmount)
    {
        // apply damage and prevent health from dropping below 0
        CurrentHP.Value = Mathf.Max(0f, CurrentHP.Value - damageAmount);

        // debugging
        Debug.Log(Character.Value + " took " + damageAmount + " damage. HP: " + CurrentHP.Value);
    }


    // called when the client's character assignment changes
    // TODO: switch player's 3D model and UI
    private void OnCharacterChanged(CharacterType prevCharacter, CharacterType newCharacter)
    {
        // debugging
        Debug.Log("Character changed from " + prevCharacter + " to " + newCharacter);
    }

    
    // called when the client's health changes
    // TODO: change health bar colour and character portrait to reflect health state
    private void OnHealthChanged(float prevHP, float newHP)
    {
        // debugging
        Debug.Log(Character.Value + " health changed from " + prevHP + " to " + newHP);
    }
}
