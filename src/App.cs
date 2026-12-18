using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("AI Key Checker")]
[assembly: System.Reflection.AssemblyProduct("AI Key Checker")]
[assembly: System.Reflection.AssemblyCompany("")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace Akc
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    class MainForm : Form
    {
        readonly TextBox _path = new TextBox();
        readonly Label _status = new Label();
        readonly Button _check = new Button();

        public MainForm()
        {
            Text = "AI Key Checker 1.0.0";
            ClientSize = new Size(440, 286);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(24, 24, 27);
            ForeColor = Color.Gainsboro;
            Font = new Font("Segoe UI", 9f);
            AllowDrop = true;

            var prov = new Label
            {
                Text = "Provider: Google Cloud (service account JSON)",
                Left = 16, Top = 14, Width = 400,
                ForeColor = Color.FromArgb(160, 160, 165)
            };

            _path.Left = 16; _path.Top = 40; _path.Width = 300;
            _path.BackColor = Color.FromArgb(39, 39, 42);
            _path.ForeColor = Color.Gainsboro;
            _path.BorderStyle = BorderStyle.FixedSingle;

            var browse = new Button
            {
                Text = "Browse...", Left = 322, Top = 39, Width = 94, Height = 24,
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(39, 39, 42),
                ForeColor = Color.Gainsboro
            };
            browse.FlatAppearance.BorderColor = Color.FromArgb(63, 63, 70);
            browse.Click += (s, e) => Browse();

            _check.Text = "Check";
            _check.Left = 16; _check.Top = 74; _check.Width = 400; _check.Height = 32;
            _check.FlatStyle = FlatStyle.Flat;
            _check.BackColor = Color.FromArgb(37, 99, 235);
            _check.ForeColor = Color.White;
            _check.FlatAppearance.BorderSize = 0;
            _check.Click += async (s, e) => await Check();

            _status.Left = 16; _status.Top = 118; _status.Width = 400; _status.Height = 118;
            _status.ForeColor = Color.FromArgb(160, 160, 165);
            _status.Text = "Pick a JSON file or drop it here.";

            var foot = new Label
            {
                Text = "Google Cloud only in 1.0 · more providers in 1.1 · nothing stored",
                Left = 16, Top = 252, Width = 410,
                ForeColor = Color.FromArgb(100, 100, 105),
                Font = new Font("Segoe UI", 7.5f)
            };

            Controls.AddRange(new Control[] { prov, _path, browse, _check, _status, foot });

            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += (s, e) =>
            {
                var f = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (f != null && f.Length > 0) _path.Text = f[0];
            };
        }

        void Browse()
        {
            using (var d = new OpenFileDialog { Filter = "JSON (*.json)|*.json|All files (*.*)|*.*" })
                if (d.ShowDialog() == DialogResult.OK) _path.Text = d.FileName;
        }

        void Say(string text, Color color)
        {
            _status.ForeColor = color;
            _status.Text = text;
        }

        async Task Check()
        {
            string file = _path.Text.Trim();
            if (file.Length == 0 || !File.Exists(file))
            {
                Say("File not found.", Color.FromArgb(248, 113, 113));
                return;
            }

            _check.Enabled = false;
            Say("Connecting...", Color.FromArgb(160, 160, 165));

            try
            {
                string json = File.ReadAllText(file);
                string email = Field(json, "client_email");
                string project = Field(json, "project_id");
                string pem = Field(json, "private_key");
                if (pem != null) pem = pem.Replace("\\n", "\n");

                if (email == null || project == null || pem == null || pem.Length < 100)
                {
                    Say("This does not look like a service account key.", Color.FromArgb(248, 113, 113));
                    return;
                }

                string token = await Token(email, pem);
                string info = await ProjectInfo(project, token);

                Say("Key active.\n\nproject: " + project + "\n" + info, Color.FromArgb(74, 222, 128));
            }
            catch (WebException we)
            {
                string body = "";
                try
                {
                    if (we.Response != null)
                        using (var r = new StreamReader(we.Response.GetResponseStream()))
                            body = r.ReadToEnd();
                }
                catch { }
                Say(Explain(body, we), Color.FromArgb(248, 113, 113));
            }
            catch (Exception ex)
            {
                Say(ex.Message, Color.FromArgb(248, 113, 113));
            }
            finally
            {
                _check.Enabled = true;
            }
        }

        static string Explain(string body, WebException we)
        {
            if (body.Contains("invalid_grant")) return "Key revoked or account disabled (invalid_grant).";
            if (body.Contains("invalid_client")) return "Invalid key (invalid_client).";
            if (body.Contains("403")) return "Key works, but the role is missing project access.";
            return "Connection error: " + we.Status;
        }

        static string Field(string json, string name)
        {
            var m = Regex.Match(json, "\"" + name + "\"\\s*:\\s*\"([\\s\\S]*?)\"\\s*[,}]");
            return m.Success ? m.Groups[1].Value : null;
        }

        static async Task<string> Token(string email, string pem)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string h = B64(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));
            string c = B64(Encoding.UTF8.GetBytes(
                "{\"iss\":\"" + email + "\",\"scope\":\"https://www.googleapis.com/auth/cloud-platform\"," +
                "\"aud\":\"https://oauth2.googleapis.com/token\",\"iat\":" + now + ",\"exp\":" + (now + 3600) + "}"));

            byte[] sig;
            using (var rsa = RSA.Create())
            {
                rsa.ImportParameters(ParseKey(pem));
                sig = rsa.SignData(Encoding.UTF8.GetBytes(h + "." + c), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }

            string jwt = h + "." + c + "." + B64(sig);
            string body = "grant_type=urn%3Aietf%3Aparams%3Aoauth%3Agrant-type%3Ajwt-bearer&assertion=" + jwt;

            string resp = await Post("https://oauth2.googleapis.com/token", body);
            var m = Regex.Match(resp, "\"access_token\"\\s*:\\s*\"([^\"]+)\"");
            if (!m.Success) throw new Exception("No token in response.");
            return m.Groups[1].Value;
        }

        static async Task<string> ProjectInfo(string project, string token)
        {
            try
            {
                string resp = await Get("https://cloudresourcemanager.googleapis.com/v1/projects/" + project, token);
                var n = Regex.Match(resp, "\"name\"\\s*:\\s*\"([^\"]+)\"");
                var s = Regex.Match(resp, "\"lifecycleState\"\\s*:\\s*\"([^\"]+)\"");
                return "name: " + (n.Success ? n.Groups[1].Value : "?") +
                       "\nstate: " + (s.Success ? s.Groups[1].Value : "?");
            }
            catch
            {
                return "state: project metadata unavailable";
            }
        }

        static async Task<string> Post(string url, string body)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = "application/x-www-form-urlencoded";
            req.Timeout = 15000;
            byte[] d = Encoding.UTF8.GetBytes(body);
            req.ContentLength = d.Length;
            using (var s = await req.GetRequestStreamAsync()) s.Write(d, 0, d.Length);
            using (var r = (HttpWebResponse)await req.GetResponseAsync())
            using (var sr = new StreamReader(r.GetResponseStream()))
                return await sr.ReadToEndAsync();
        }

        static async Task<string> Get(string url, string token)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Headers.Add("Authorization", "Bearer " + token);
            req.Timeout = 15000;
            using (var r = (HttpWebResponse)await req.GetResponseAsync())
            using (var sr = new StreamReader(r.GetResponseStream()))
                return await sr.ReadToEndAsync();
        }

        static string B64(byte[] b)
        {
            return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static void Expect(byte[] d, ref int i, byte tag)
        {
            if (d[i++] != tag) throw new Exception("Invalid key format.");
        }

        static int Len(byte[] d, ref int i)
        {
            int l = d[i++];
            if (l < 0x80) return l;
            int n = l & 0x7f, v = 0;
            for (int k = 0; k < n; k++) v = (v << 8) | d[i++];
            return v;
        }

        static byte[] Int(byte[] d, ref int i)
        {
            Expect(d, ref i, 0x02);
            int l = Len(d, ref i), s = i;
            i += l;
            while (l > 1 && d[s] == 0) { s++; l--; }
            var r = new byte[l];
            Array.Copy(d, s, r, 0, l);
            return r;
        }

        static RSAParameters ParseKey(string pem)
        {
            bool pkcs1 = pem.Contains("BEGIN RSA PRIVATE KEY");
            string b = Regex.Replace(pem, "-----[^-]+-----", "").Replace("\r", "").Replace("\n", "").Replace(" ", "");
            byte[] der = Convert.FromBase64String(b);
            int i = 0;
            Expect(der, ref i, 0x30); Len(der, ref i);

            if (!pkcs1)
            {
                Int(der, ref i);
                Expect(der, ref i, 0x30); int al = Len(der, ref i); i += al;
                Expect(der, ref i, 0x04); Len(der, ref i);
                Expect(der, ref i, 0x30); Len(der, ref i);
            }

            var p = new RSAParameters();
            Int(der, ref i);
            p.Modulus = Int(der, ref i);
            p.Exponent = Int(der, ref i);
            p.D = Int(der, ref i);
            p.P = Int(der, ref i);
            p.Q = Int(der, ref i);
            p.DP = Int(der, ref i);
            p.DQ = Int(der, ref i);
            p.InverseQ = Int(der, ref i);
            return p;
        }
    }
}
