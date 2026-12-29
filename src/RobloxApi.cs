using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace MultiRobloxGrid
{
    internal class RobloxUser
    {
        public long Id;
        public string Name;
        public string DisplayName;
    }

    internal static class RobloxApi
    {
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        const string UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) MultiRobloxGrid/1.0";

        static RobloxApi()
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
            ServicePointManager.Expect100Continue = false;
        }

        class Resp
        {
            public int Status;
            public string Body;
            public WebHeaderCollection Headers;
        }

        static Resp Send(string method, string url, string cookie, string body, string csrf)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.UserAgent = UA;
            req.Accept = "application/json";
            req.Referer = "https://www.roblox.com/";
            req.Headers["Origin"] = "https://www.roblox.com";
            req.Timeout = 20000;
            req.AllowAutoRedirect = false;
            if (cookie != null) req.Headers[HttpRequestHeader.Cookie] = ".ROBLOSECURITY=" + cookie;
            if (csrf != null) req.Headers["x-csrf-token"] = csrf;
            if (method == "POST")
            {
                req.Headers["RBXAuthenticationNegotiation"] = "1";
                req.ContentType = "application/json";
                byte[] data = Encoding.UTF8.GetBytes(body ?? "");
                req.ContentLength = data.Length;
                using (var s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            }
            HttpWebResponse res;
            try { res = (HttpWebResponse)req.GetResponse(); }
            catch (WebException ex)
            {
                res = ex.Response as HttpWebResponse;
                if (res == null) throw;
            }
            using (res)
            using (var sr = new StreamReader(res.GetResponseStream()))
                return new Resp { Status = (int)res.StatusCode, Body = sr.ReadToEnd(), Headers = res.Headers };
        }

        /// <summary>Roblox rejected the saved login (signed out, password changed, or expired).</summary>
        public class LoginExpiredException : Exception
        {
            public LoginExpiredException() : base("That login has expired or isn't valid.") { }
        }

        /// <summary>Validates a .ROBLOSECURITY cookie and returns the account it belongs to.</summary>
        public static RobloxUser GetAuthenticatedUser(string cookie)
        {
            var r = Send("GET", "https://users.roblox.com/v1/users/authenticated", cookie, null, null);
            if (r.Status != 200)
            {
                if (r.Status == 401) throw new LoginExpiredException();
                throw new Exception("Roblox didn't answer properly (error " + r.Status + "). Try again in a minute.");
            }
            var d = Json.Deserialize<Dictionary<string, object>>(r.Body);
            return new RobloxUser
            {
                Id = Convert.ToInt64(d["id"]),
                Name = Convert.ToString(d["name"]),
                DisplayName = Convert.ToString(d["displayName"])
            };
        }

        /// <summary>Exchanges the cookie for a one-time authentication ticket used to launch the client.</summary>
        public static string GetAuthTicket(string cookie)
        {
            const string url = "https://auth.roblox.com/v1/authentication-ticket/";
            var r = Send("POST", url, cookie, "", null);
            string csrf = r.Headers["x-csrf-token"];
            if (r.Status == 403 && !string.IsNullOrEmpty(csrf))
                r = Send("POST", url, cookie, "", csrf);
            string ticket = r.Headers["rbx-authentication-ticket"];
            if (string.IsNullOrEmpty(ticket))
                throw new Exception(r.Status == 401
                    ? "Login expired. Right-click the account and choose Sign in again."
                    : "Roblox refused the login (error " + r.Status + "). Try again in a minute.");
            return ticket;
        }

        /// <summary>Whether Roblox can be reached right now.</summary>
        public static bool Online()
        {
            string test = Environment.GetEnvironmentVariable("MRG_TEST_OFFLINE"); // test aid: offline while this file exists
            if (!string.IsNullOrEmpty(test)) return !File.Exists(test);
            return GetLatestClientVersion() != null;
        }

        /// <summary>Latest live Windows client version, e.g. "version-abc123". Null if unknown.</summary>
        public static string GetLatestClientVersion()
        {
            try
            {
                var r = Send("GET", "https://clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer", null, null, null);
                if (r.Status != 200) return null;
                var d = Json.Deserialize<Dictionary<string, object>>(r.Body);
                return Convert.ToString(d["clientVersionUpload"]);
            }
            catch { return null; }
        }

        /// <summary>userId -> headshot image URL (150x150 PNG).</summary>
        public static Dictionary<long, string> GetHeadshotUrls(IEnumerable<long> ids)
        {
            var result = new Dictionary<long, string>();
            string list = string.Join(",", ids);
            if (list.Length == 0) return result;
            var r = Send("GET", "https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds=" + list + "&size=150x150&format=Png&isCircular=false", null, null, null);
            if (r.Status != 200) return result;
            var d = Json.Deserialize<Dictionary<string, object>>(r.Body);
            foreach (object o in (System.Collections.ArrayList)d["data"])
            {
                var e = (Dictionary<string, object>)o;
                if (Convert.ToString(e["state"]) == "Completed" && e["imageUrl"] != null)
                    result[Convert.ToInt64(e["targetId"])] = Convert.ToString(e["imageUrl"]);
            }
            return result;
        }

        /// <summary>placeId -> game picture URL (16:9 PNG).</summary>
        public static Dictionary<long, string> GetPlacePictureUrls(List<long> placeIds)
        {
            var result = new Dictionary<long, string>();
            for (int i = 0; i < placeIds.Count; i += 50)
            {
                string ids = string.Join(",", placeIds.GetRange(i, Math.Min(50, placeIds.Count - i)));
                var r = Send("GET", "https://thumbnails.roblox.com/v1/assets?assetIds=" + ids + "&size=768x432&format=Png", null, null, null);
                if (r.Status != 200) continue;
                var d = Json.Deserialize<Dictionary<string, object>>(r.Body);
                foreach (object o in (System.Collections.ArrayList)d["data"])
                {
                    var e = (Dictionary<string, object>)o;
                    if (Convert.ToString(e["state"]) == "Completed" && e["imageUrl"] != null)
                        result[Convert.ToInt64(e["targetId"])] = Convert.ToString(e["imageUrl"]);
                }
            }
            return result;
        }

        public static byte[] Download(string url)
        {
            using (var wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.UserAgent] = UA;
                return wc.DownloadData(url);
            }
        }

        public static string GetPlaceName(long placeId)
        {
            try
            {
                var r = Send("GET", "https://economy.roblox.com/v2/assets/" + placeId + "/details", null, null, null);
                if (r.Status != 200) return null;
                var d = Json.Deserialize<Dictionary<string, object>>(r.Body);
                return Convert.ToString(d["Name"]);
            }
            catch { return null; }
        }
    }
}
