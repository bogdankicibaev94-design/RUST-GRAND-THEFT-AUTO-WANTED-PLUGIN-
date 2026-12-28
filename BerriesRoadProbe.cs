using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("BerriesRoadProbe", "HyperX", "1.3.1")]
    [Description("Road endpoint connectivity and monument diagnostics")]
    public class BerriesRoadProbe : RustPlugin
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private class RoadData
        {
            public int Index;
            public string Name;
            public Vector3 Start;
            public Vector3 End;
            public float Length;
            public int PointCount;
            public bool Valid;
        }

        private object Read(object o, string n)
        {
            if (o == null) return null;
            try
            {
                Type t = o.GetType();
                FieldInfo f = t.GetField(n, F);
                if (f != null) return f.GetValue(o);
                PropertyInfo p = t.GetProperty(n, F);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o, null);
            }
            catch { }
            return null;
        }

        private string Txt(object o)
        {
            if (o == null) return "null";
            string s;
            try { s = o.ToString(); } catch { s = "?"; }
            return s.Length > 65 ? s.Substring(0, 65) : s;
        }

        private const ulong OwnerUserId = 76561199705997204UL;

        private void OnServerInitialized()
        {
            timer.Once(5f, Scan);
        }

        [ChatCommand("roadprobe")]
        private void Cmd(BasePlayer p, string c, string[] a)
        {
            if (p == null || p.userID != OwnerUserId) return;
            Scan();
        }

        private void Scan()
        {
            List<string> output = new List<string>();
            List<RoadData> data = new List<RoadData>();
            output.Add("========== BERRIES ROAD GRAPH 1.3 ==========");

            try
            {
                object terrainPath = TerrainMeta.Path;
                IEnumerable roads = Read(terrainPath, "Roads") as IEnumerable;
                if (roads == null) throw new Exception("Roads collection unavailable");

                int total = 0;
                foreach (object road in roads)
                {
                    object spline = Read(road, "Path");
                    Vector3[] points = Read(spline, "Points") as Vector3[];
                    float length = Read(spline, "Length") is float ? (float)Read(spline, "Length") : 0f;
                    RoadData d = new RoadData();
                    d.Index = total;
                    d.Name = Txt(Read(road, "Name"));
                    d.Length = length;
                    d.PointCount = points == null ? 0 : points.Length;

                    if (points != null && points.Length >= 2)
                    {
                        int min = Read(spline, "MinIndex") is int ? (int)Read(spline, "MinIndex") : 0;
                        int max = Read(spline, "MaxIndex") is int ? (int)Read(spline, "MaxIndex") : points.Length - 1;
                        min = Mathf.Clamp(min, 0, points.Length - 1);
                        max = Mathf.Clamp(max, 0, points.Length - 1);
                        d.Start = points[min];
                        d.End = points[max];
                        d.Valid = true;
                    }

                    data.Add(d);
                    total++;
                }

                int valid = 0;
                int pointTotal = 0;
                foreach (RoadData d in data)
                {
                    if (d.Valid) valid++;
                    pointTotal += d.PointCount;
                }

                output.Add("[ROADS] Total=" + total + " | ValidSplines=" + valid + " | Points=" + pointTotal);

                List<Tuple<float, string>> links = new List<Tuple<float, string>>();
                for (int i = 0; i < data.Count; i++)
                {
                    if (!data[i].Valid) continue;
                    for (int j = i + 1; j < data.Count; j++)
                    {
                        if (!data[j].Valid) continue;
                        float d1 = Vector3.Distance(data[i].Start, data[j].Start);
                        float d2 = Vector3.Distance(data[i].Start, data[j].End);
                        float d3 = Vector3.Distance(data[i].End, data[j].Start);
                        float d4 = Vector3.Distance(data[i].End, data[j].End);
                        float best = Mathf.Min(Mathf.Min(d1, d2), Mathf.Min(d3, d4));
                        if (best <= 40f)
                            links.Add(new Tuple<float, string>(best, "R" + i + "<->R" + j + " = " + best.ToString("F1") + "m"));
                    }
                }

                links.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                output.Add("[CONNECTIONS] Endpoint pairs within 40m=" + links.Count);
                for (int i = 0; i < links.Count && i < 5; i++)
                    output.Add("[LINK] " + links[i].Item2);

                for (int i = 0; i < data.Count && i < 2; i++)
                {
                    RoadData d = data[i];
                    output.Add("[SAMPLE R" + i + "] Points=" + d.PointCount + " Length=" + d.Length.ToString("F0") + " Start=" + d.Start.ToString("F0") + " End=" + d.End.ToString("F0"));
                }

                ScanMonuments(output);
            }
            catch (Exception ex)
            {
                output.Add("[ERROR] " + ex.GetType().Name + ": " + Txt(ex.Message));
            }

            foreach (string line in output) Puts(line);
            Puts("========== END ROAD GRAPH ==========");
        }

        private void ScanMonuments(List<string> output)
        {
            Type mt = null;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                catch { continue; }
                if (types == null) continue;
                foreach (Type t in types)
                {
                    if (t != null && t.Name == "MonumentInfo" && typeof(Component).IsAssignableFrom(t))
                    {
                        mt = t;
                        break;
                    }
                }
                if (mt != null) break;
            }

            if (mt == null)
            {
                output.Add("[MONUMENTS] MonumentInfo not found");
                return;
            }

            try
            {
                UnityEngine.Object[] all = UnityEngine.Object.FindObjectsOfType(mt);
                output.Add("[MONUMENTS] Count=" + (all == null ? 0 : all.Length));
                HashSet<string> seen = new HashSet<string>();
                int shown = 0;
                for (int i = 0; all != null && i < all.Length && shown < 5; i++)
                {
                    Component c = all[i] as Component;
                    if (c == null) continue;
                    string n = c.gameObject == null ? c.name : c.gameObject.name;
                    if (!seen.Add(n)) continue;
                    output.Add("[RT] " + n + " | " + c.transform.position.ToString("F0"));
                    shown++;
                }
            }
            catch (Exception ex)
            {
                output.Add("[MONUMENTS] Error=" + ex.GetType().Name);
            }
        }
    }
}