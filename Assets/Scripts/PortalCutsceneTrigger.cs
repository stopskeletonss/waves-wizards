using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

public class SceneTransitionTrigger : NetworkBehaviour
{
    [Header("Scene Transition")]
    [SerializeField] private string sceneToLoad = "NetworkTest";
    [SerializeField] private float transitionDelay = 2f;

    [Header("CutsceneCamera")]
    [SerializeField] private Camera cutsceneCamera;
    [SerializeField] private float cameraMoveSpeed = 0.5f;
    [SerializeField] private float cameraMoveDuration = 8f;

    [Header("Character Positions")]
    [SerializeField] private Transform[] startPositions = new Transform[4];
    [SerializeField] private Transform[] targetPositions = new Transform[4];

    [Header("Cube Collision")]
    [SerializeField] private Collider cubeCollider;

    [Header("Movement")]
    [SerializeField] private float runSpeed = 8f;
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float pause = 1f;
    [SerializeField]
    [Range(0.1f, 0.9f)]
    private float runPortion = 0.65f;

    private bool cutsceneStarted = false;
    private bool sceneLoading = false;

    private readonly HashSet<ulong> expectedPlayers = new HashSet<ulong>(); // players the server is waiting for
    private readonly HashSet<ulong> completedPlayers = new HashSet<ulong>(); // players finished the cutscene


    // -------------------------------------------------------
    // networking
    // -------------------------------------------------------

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }



    // -------------------------------------------------------
    // portal trigger
    // -------------------------------------------------------

    private void OnTriggerEnter(Collider other)
    {
        // only let the server handle the cutscene so it happens for everyone
        if (!IsServer)
            return;

        // prevent multiple players from triggering the cutscene
        if (cutsceneStarted)
            return;

        NetworkObject player = other.GetComponentInParent<NetworkObject>();

        if (player == null || !player.IsPlayerObject)
            return;

        // start the cutscene
        cutsceneStarted = true;
        StartCutsceneForEveryone();
    }


    private void StartCutsceneForEveryone()
    {
        // get all the currently connected clients
        List<NetworkClient> clients = new List<NetworkClient>(NetworkManager.Singleton.ConnectedClientsList);

        // give each client a position index
        clients.Sort((a, b) => a.ClientId.CompareTo(b.ClientId));
        expectedPlayers.Clear();
        completedPlayers.Clear();

        for (int i = 0; i < clients.Count; i++)
        {
            ulong clientId = clients[i].ClientId;
            expectedPlayers.Add(clientId);

            ClientRpcParams rpcParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new ulong[] { clientId }
                }
            };
            StartCutsceneClientRpc(i, rpcParams);
        }
    }



    // -------------------------------------------------------
    // cutscene
    // -------------------------------------------------------

    [ClientRpc]
    private void StartCutsceneClientRpc(int playerIndex, ClientRpcParams rpcParams = default)
    {
        // get the local player
        NetworkObject localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;
        FirstPersonController controller = localPlayer.GetComponent<FirstPersonController>();
        Rigidbody rb = localPlayer.GetComponent<Rigidbody>();
        CapsuleCollider playerCapsule = localPlayer.GetComponent<CapsuleCollider>();

        Physics.IgnoreCollision(playerCapsule, cubeCollider, true); // ignore collision with the cube behind the portal

        controller.DisableForCutscene(); // disable controls/camera/UI for that player

        // enable the cutscene camera
        cutsceneCamera.gameObject.SetActive(true);
        cutsceneCamera.enabled = true;

        // slowly move the camera during the cutscene
        StartCoroutine(MoveCutsceneCamera());

        // start this player's movement for the cutscene
        StartCoroutine(PlayCharacterMovement(
            localPlayer.transform,
            rb,
            playerCapsule,
            startPositions[playerIndex],
            targetPositions[playerIndex]
        ));
    }


    // moves the camera towards the portal during the cutscene
    private IEnumerator MoveCutsceneCamera()
    {
        float elapsed = 0f;

        // normalize so direction controls movement direction, not speed
        Vector3 cameraMoveDirection = new Vector3(0f, 0f, 1f);
        Vector3 direction = cameraMoveDirection.normalized;

        while (elapsed < cameraMoveDuration)
        {
            cutsceneCamera.transform.position += direction * cameraMoveSpeed * Time.deltaTime;

            elapsed += Time.deltaTime;
            yield return null;
        }
    }


    private IEnumerator PlayCharacterMovement(Transform player, Rigidbody rb, CapsuleCollider capsule, Transform start, Transform target)
    {
        Vector3 startPosition = start.position;
        Vector3 targetPosition = target.position;

        // calculate the height offset using the player's collider
        float bottomOffset = player.position.y - capsule.bounds.min.y;

        // adjust the start and target positions based on the collider height
        startPosition.y += bottomOffset;
        targetPosition.y += bottomOffset;

        // ensure the character is facing the portal
        Vector3 direction = targetPosition - startPosition;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
            player.rotation = Quaternion.LookRotation(direction);

        // save the original Rigidbody settings
        bool originalKinematicState = rb.isKinematic;
        bool originalGravityState = rb.useGravity;

        // stop existing movement before starting the cutscene
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        rb.useGravity = false;

        // position the character at its starting position
        player.position = startPosition;

        // run towards the portal (interpolate)
        Vector3 runEndPosition = Vector3.Lerp(startPosition, targetPosition, runPortion);
        FirstPersonController controller = player.GetComponent<FirstPersonController>();
        controller.SetCutsceneAnim(true, true);
        yield return MoveCharacter(rb, startPosition, runEndPosition, runSpeed);

        // stop moving and play idle animation
        controller.SetCutsceneAnim(false, false);
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        yield return new WaitForSeconds(pause);

        // walk the rest of the way into the portal
        controller.SetCutsceneAnim(true, false);
        yield return MoveCharacter(rb, runEndPosition, targetPosition, walkSpeed);

        // restore the original Rigidbody settings
        rb.isKinematic = originalKinematicState;
        rb.useGravity = originalGravityState;

        // re-enable collision with cube behind portal
        NetworkObject localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;
        CapsuleCollider playerCapsule = localPlayer.GetComponent<CapsuleCollider>();
        Physics.IgnoreCollision(playerCapsule, cubeCollider, false);

        controller.SetCutsceneAnim(false, false); // set animation to idle

        // tell the server this player has finished the cutscene
        NotifyCutsceneCompleteServerRpc();
    }


    private IEnumerator MoveCharacter(Rigidbody rb, Vector3 start, Vector3 dest, float speed)
    {
        rb.position = start;

        // while the player is still not at their destination
        while (Vector3.Distance(rb.position, dest) > 0.01f)
        {
            Vector3 nextPosition = Vector3.MoveTowards(rb.position, dest, speed * Time.fixedDeltaTime);
            rb.MovePosition(nextPosition);
            yield return new WaitForFixedUpdate();
        }
        rb.MovePosition(dest);
        yield return new WaitForFixedUpdate();
    }


    [ServerRpc(RequireOwnership = false)]
    private void NotifyCutsceneCompleteServerRpc(ServerRpcParams rpcParams = default)
    {
        ulong clientId = rpcParams.Receive.SenderClientId;

        // prevent duplicate completion notifications for the same player
        if (completedPlayers.Contains(clientId))
            return;

        completedPlayers.Add(clientId);

        // load the next scene once everyone has finished
        if (completedPlayers.Count >= expectedPlayers.Count)
        {
            StartCoroutine(LoadNextSceneAfterDelay());
        }
    }



    // -------------------------------------------------------
    // player disconnects
    // -------------------------------------------------------

    private void OnClientDisconnected(ulong clientId)
    {
        if (!cutsceneStarted || sceneLoading)
            return;

        // stop waiting for disconnected players.
        expectedPlayers.Remove(clientId);
        completedPlayers.Remove(clientId);

        // check whether everyone remaining has finished
        if (completedPlayers.Count >= expectedPlayers.Count)
            StartCoroutine(LoadNextSceneAfterDelay());
    }



    // -------------------------------------------------------
    // load next scene
    // -------------------------------------------------------

    // wait to load the next scene until after the transition delay
    private IEnumerator LoadNextSceneAfterDelay()
    {
        if (sceneLoading)
            yield break;

        sceneLoading = true;

        yield return new WaitForSeconds(transitionDelay);

        LoadNextScene();
    }


    private void LoadNextScene()
    {
        if (sceneLoading && !IsServer)
            return;

        sceneLoading = true;

        NetworkManager.Singleton.SceneManager.LoadScene(
            sceneToLoad,
            LoadSceneMode.Single
        );
    }
}
