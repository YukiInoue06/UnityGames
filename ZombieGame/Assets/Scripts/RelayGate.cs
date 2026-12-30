using System;
using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// UnityのRelayを通して、部屋の人どうしをつなぐ。全員が中継の機械につなぎに行くので、家の回線でもそのまま遊べる。
    /// 使うには、プロジェクトをUnity Cloudにつなぎ、そこでRelayを使えるようにしておく。
    /// </summary>
    public class RelayGate : IRoomGate
    {
        private const string Protocol = "wss"; // ブラウザで使えるのは、これだけ

        public async Task<string> OpenAsync(UnityTransport transport, int guests)
        {
            await SignInAsync();
            Allocation allocation = await AllocateAsync(guests);
            string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            transport.SetRelayServerData(allocation.ToRelayServerData(Protocol));
            return code;
        }

        public async Task EnterAsync(UnityTransport transport, string code)
        {
            await SignInAsync();
            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code);
            transport.SetRelayServerData(allocation.ToRelayServerData(Protocol));
        }

        // 名前や連絡先は使わない。端末ごとに、Unityが決めた番号だけでつなぐ
        private static async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private static async Task<Allocation> AllocateAsync(int guests)
        {
            try
            {
                return await RelayService.Instance.CreateAllocationAsync(guests, NearRegion());
            }
            catch (RelayServiceException error) when (error.Reason == RelayExceptionReason.RegionNotFound)
            {
                return await RelayService.Instance.CreateAllocationAsync(guests);
            }
        }

        // 中継の機械が遠いと、動きが遅れて見える。ブラウザでは速さを測って選べないので、部屋の主の時計が
        // 世界の時刻からどれだけずれているかで、近くを選ぶ
        private static string NearRegion()
        {
            double hours = Math.Round((DateTime.Now - DateTime.UtcNow).TotalHours * 2) / 2;
            if (hours >= 9.5) return "australia-southeast1";
            if (hours >= 8.5) return "asia-northeast1";
            if (hours >= 6.5) return "asia-southeast1";
            if (hours >= 3.5) return "asia-south1";
            if (hours >= -1.5) return "europe-west4";
            if (hours >= -3.5) return "southamerica-east1";
            return hours >= -6.5 ? "us-east4" : "us-west2";
        }

        public string Explain(Exception error)
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId)) return "ONLINE PLAY IS NOT SET UP YET";
            if (!(error is RelayServiceException relay)) return "COULD NOT REACH THE SERVER";
            switch (relay.Reason)
            {
                case RelayExceptionReason.JoinCodeNotFound:
                case RelayExceptionReason.AllocationNotFound:
                case RelayExceptionReason.EntityNotFound:
                case RelayExceptionReason.InvalidArgument:
                case RelayExceptionReason.InvalidRequest:
                    return "NO ROOM WITH THAT CODE";
                case RelayExceptionReason.RateLimited:
                    return "TOO MANY TRIES. WAIT A MOMENT";
                default:
                    return "COULD NOT REACH THE SERVER";
            }
        }
    }
}
