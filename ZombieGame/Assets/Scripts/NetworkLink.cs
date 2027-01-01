using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>部屋の主まで、どうやってつなぐか。</summary>
    public interface IRoomGate
    {
        /// <summary>guests人までが入れる部屋を用意し、入るための文字を返す。</summary>
        Task<string> OpenAsync(UnityTransport transport, int guests);

        /// <summary>codeの部屋に入る用意をする。</summary>
        Task EnterAsync(UnityTransport transport, string code);

        /// <summary>うまくいかなかったわけを、遊ぶ人に見せる短い文にする。</summary>
        Phrase Explain(Exception error);
    }

    /// <summary>
    /// Netcode for GameObjectsで、部屋の人どうしをつなぐ。使うのは、つながりとデータのやりとりだけ。
    /// だれがいるか、何を送るかは、RoomとOnlineMatchが決める。
    /// </summary>
    public class NetworkLink : MonoBehaviour, IRoomLink
    {
        private const string MessageName = "Zombest";
        // 返事がなくなってから、いなくなったとみなすまでの時間 (ミリ秒)
        private const int DisconnectTime = 15000;
        private const int ConnectAttempts = 15; // 1秒に1回

        private readonly Dictionary<ulong, byte[]> greetings = new Dictionary<ulong, byte[]>();
        private NetworkManager manager;
        private UnityTransport transport;
        private Room room;
        private string code;
        private bool closed;

        /// <summary>つなぎ方。いつもはUnityのRelayを通す。</summary>
        public static IRoomGate Gate { get; set; } = new RelayGate();

        /// <summary>部屋を作り、Room.Currentにする。できあがると、部屋の文字が決まる。</summary>
        public static void CreateRoom(int character)
        {
            NetworkLink link = Create(true, character);
            link.Connect(link.OpenAsync());
        }

        /// <summary>codeの部屋に入りに行き、Room.Currentにする。</summary>
        public static void JoinRoom(string code, int character)
        {
            NetworkLink link = Create(false, character);
            link.code = code;
            link.Connect(link.EnterAsync());
        }

        private static NetworkLink Create(bool isHost, int character)
        {
            // NetworkManagerは、シーンを読み込み直しても消えない
            NetworkLink link = new GameObject(nameof(NetworkLink)).AddComponent<NetworkLink>();
            link.room = new Room(link, isHost, character);
            link.transport = link.gameObject.AddComponent<UnityTransport>();
            link.transport.UseWebSockets = true; // ブラウザで使えるのは、これだけ
            link.transport.DisconnectTimeoutMS = DisconnectTime;
            link.transport.MaxConnectAttempts = ConnectAttempts;

            link.manager = link.gameObject.AddComponent<NetworkManager>();
            link.manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = link.transport,
                EnableSceneManagement = false,
                ConnectionApproval = true,
                ConnectionData = link.room.Greeting
            };
            link.manager.ConnectionApprovalCallback = link.Approve;
            link.manager.OnClientConnectedCallback += link.NoticeConnected;
            link.manager.OnClientDisconnectCallback += link.NoticeDisconnected;
            link.manager.OnTransportFailure += link.NoticeFailure;
            return link;
        }

        private async void Connect(Task connection)
        {
            try
            {
                await connection;
            }
            catch (Exception error)
            {
                if (closed) return;
                Debug.LogWarning($"部屋につながりませんでした: {error}");
                room.Fail(Gate.Explain(error));
            }
        }

        private async Task OpenAsync()
        {
            code = await Gate.OpenAsync(transport, Room.MaxMembers - 1);
            if (closed) return; // 待っている間に、やめた
            if (!manager.StartHost()) throw new InvalidOperationException("StartHost");
            Listen();
            room.Open(manager.LocalClientId, code);
        }

        private async Task EnterAsync()
        {
            await Gate.EnterAsync(transport, code);
            if (closed) return;
            if (!manager.StartClient()) throw new InvalidOperationException("StartClient");
            Listen();
        }

        private void Listen()
        {
            manager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, Receive);
        }

        // ---- 入ってくる人 ----

        private void Approve(
            NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool isOwn = request.ClientNetworkId == NetworkManager.ServerClientId;
            Phrase refusal = isOwn ? null : room.Refusal(request.Payload);
            response.Approved = refusal == null;
            response.Reason = refusal?.English; // 受け取った端末が、自分の言語に直す
            if (!isOwn && response.Approved) greetings[request.ClientNetworkId] = request.Payload;
        }

        private void NoticeConnected(ulong id)
        {
            if (!manager.IsServer) room.Connect(manager.LocalClientId, code);
            else if (greetings.TryGetValue(id, out byte[] greeting))
            {
                greetings.Remove(id);
                room.Add(id, greeting);
            }
        }

        private void NoticeDisconnected(ulong id)
        {
            if (closed) return;
            if (manager.IsServer && id != manager.LocalClientId)
            {
                greetings.Remove(id);
                room.Remove(id);
                return;
            }

            string reason = manager.DisconnectReason;
            // 断られたときだけは、部屋の主が書いたわけを出す
            if (!room.IsOpen) room.Fail(Room.RefusalOf(reason) ?? Words.CouldNotJoin);
            else room.Fail(Words.HostHasLeft);
        }

        private void NoticeFailure()
        {
            if (!closed) room.Fail(Words.ConnectionLost);
        }

        // ---- やりとり ----

        public void Send(ulong to, Packet packet, bool reliable)
        {
            if (closed || !manager.IsListening || manager.ShutdownInProgress) return;
            using FastBufferWriter writer = new FastBufferWriter(packet.Length, Allocator.Temp);
            writer.WriteBytesSafe(packet.Data, packet.Length);
            manager.CustomMessagingManager.SendNamedMessage(
                MessageName, to, writer, reliable ? NetworkDelivery.ReliableSequenced : NetworkDelivery.Unreliable);
        }

        private void Receive(ulong from, FastBufferReader reader)
        {
            if (closed) return;
            byte[] data = new byte[reader.Length - reader.Position];
            reader.ReadBytesSafe(ref data, data.Length);
            room.Receive(from, new Packet(data));
        }

        public void Close()
        {
            if (closed) return;
            closed = true;
            manager.Shutdown();
        }

        // 出て行くことを相手に送り終えてから、片付ける
        private void Update()
        {
            if (closed && !manager.ShutdownInProgress) Destroy(gameObject);
        }

        // ゲームを閉じるときも、いなくなったことがすぐに伝わるようにする
        private void OnApplicationQuit()
        {
            Close();
        }
    }
}
