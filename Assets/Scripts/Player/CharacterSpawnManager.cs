
using UnityEngine;
using Unity.Netcode;
using System.Collections;


public class CharacterSpawnManager : NetworkBehaviour
{
    [Header("Character Spawn Points")]
    [SerializeField] private Transform hexSpawn;
    [SerializeField] private Transform cyrusSpawn;
    [SerializeField] private Transform snickerdoodleSpawn;
    [SerializeField] private Transform orionSpawn;


    public override void OnNetworkSpawn()
    {
        // only allow the server to assign positions
        if (IsServer)
            StartCoroutine(PositionPlayers());
    }


    // positions the players at their dedicated spawn points based on their character
    private IEnumerator PositionPlayers()
    {
        // variables used to wait for character assignments
        float timeout = 10f;
        float elapsed = 0f;

        // wait for all players to spawn before positioning them
        while (elapsed < timeout)
        {
            bool spawned = true;

            // for each player connected to the server
            foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
            {
                if (client.PlayerObject == null) // check if the player has not spawned 
                {
                    spawned = false;
                    break;
                }

                PlayerStatus playerStatus = client.PlayerObject.GetComponent<PlayerStatus>();

                if (playerStatus == null)
                {
                    spawned = false;
                    break;
                }

                if (playerStatus.Character.Value == CharacterType.Unassigned)
                {
                    spawned = false;
                    break;
                }
            }

            if (spawned)
                break;

            elapsed += Time.deltaTime;
            yield return null;
        }

        // assign positions
        foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
        {
            if (client.PlayerObject == null)
                continue;

            PlayerStatus playerStatus = client.PlayerObject.GetComponent<PlayerStatus>();

            if (playerStatus == null)
                continue;

            CharacterType character = playerStatus.Character.Value; // get the player's assigned character
            Transform spawnPoint = GetSpawnPoint(character); // get the spawn point for that character

            if (spawnPoint == null)
                continue;

            Debug.Log($"Assigning {character} spawn to client {client.ClientId}");

            // set the position of the player to that spawn point
            playerStatus.SetSpawnPositionClientRpc(spawnPoint.position, spawnPoint.rotation, new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { client.ClientId }
                }
            });
        }
    }


    // positions a single player (for players who join after the host aka mostly for the Hub)
    public bool PositionPlayer(NetworkClient client)
    {
        if (!IsSpawned || !IsServer)
            return false;

        if (client == null || client.PlayerObject == null)
            return false;

        PlayerStatus playerStatus = client.PlayerObject.GetComponent<PlayerStatus>();

        if (playerStatus == null)
            return false;

        CharacterType character = playerStatus.Character.Value; // get the player's character
        Transform spawnPoint = GetSpawnPoint(character); // get the character's spawn point

        if (spawnPoint == null)
            return false;

        Debug.Log($"Positioning client {client.ClientId} as {character}");

        playerStatus.SetSpawnPositionClientRpc(
            spawnPoint.position,
            spawnPoint.rotation,
            new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { client.ClientId }
                }
            });

        return true;
    }


    // gets the spawn point of the passed character
    private Transform GetSpawnPoint(CharacterType character)
    {
        switch (character)
        {
            case CharacterType.Hex:
                return hexSpawn;

            case CharacterType.Cyrus:
                return cyrusSpawn;

            case CharacterType.Snickerdoodle:
                return snickerdoodleSpawn;

            case CharacterType.Orion:
                return orionSpawn;

            default:
                return null;
        }
    }
}
