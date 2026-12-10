// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor's vehicles and garages: each garage and its parking spots and the cars in them, a parked car's
// plate, giving a garage, adding a car to a free spot, the three upgrades a parked car can take (turbo, transmission,
// nitrous) and taking a car out of the save.
//
// Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage): where each value is, which values the game
// writes, what is checked before writing and what is refused are as Save Garage found them on game-written saves
// (engine/garage.py with garagedata.py, garagestock.py, vehicles_compendium.py, compendium.py, checklist.py,
// challenges.py and activities2.mirror_trackers, GPL-3.0 with the additional terms in its NOTICE). This is a modified
// version, not Save Garage, and NotHGM does not make, check or support it. Like SaveMoney and SaveMore, every value is
// changed in place in the text, its old token read first, and rows are appended the way Save Garage appends them.
// Not offered here: what Save Garage keeps behind its "experimental" switch, and the paid edition cars and garages.
// One change from Save Garage: a column a removal leaves empty is written {"$content":"..."}, the game's own form for
// an empty one, where Save Garage leaves "$data":[].

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace XboxGameTrainer
{
    /// A vehicle of the save (inventory 0, Lucia's, holds every vehicle and property of both characters).
    public sealed class VehiclesCar
    {
        public string Model;            // model hash, 8 hex digits; null when the row's item is no known model
        public string Label;            // the model's name in the game (or the item hash)
        public string Where;            // "garage", "exclusive" (an edition car), "impound" or "storage" (out in the world)
        public string Property;         // the property it stands at, 8 hex digits, or null
        public string PropertyLabel;
        public int Spot = -1;           // its spot in that garage, from 0; -1 none
        public string SpotId;           // "<property>:<spot>" ("<property>:ambient:<spot>" in a safehouse's parking), or null
        public bool HasRecord;          // it has a vehicle record (SaveKey not 0)
        public string Key;              // its record id (SaveKey), 8 hex digits, or null: names the car in Plates/Upgrades/Remove
        public string Plate;            // the plate the save holds for it, as the game shows it ("SAV  GAR"), or null
        public bool PlateEdit;          // the plate can be changed
        public string PlateWhy;         // why not: no_record, not_parked, shared, layout, street_record, no_plate; null when it can
        public bool PlateReverts;       // its plate ends in a blank: the game shows the registered plate instead
        public bool UpgradeEdit;        // upgrades can be added
        public List<string> Installed = new List<string>(), CanAdd = new List<string>(), Blocked = new List<string>();
    }

    /// A parking spot of a garage the save owns.
    public sealed class VehiclesSpot
    {
        public string Id;               // "<property>:<spot>" or "<property>:ambient:<spot>"
        public string Property, Label;  // the property (8 hex digits) and its name
        public string Garage;           // "garage_01" .. "garage_03" (1 to 3 spots)
        public int Index;               // from 0
        public bool Ambient;            // a story safehouse's parking: shown, never filled here
        public bool Free;
    }

    /// A property the game has (owned or not).
    public sealed class VehiclesProperty
    {
        public string Id, Kind, Label;  // kind: garage, edition, unavailable, safehouse, story, impound
        public bool Owned;
        public bool LayoutOk;           // an owned one's rows are as the game writes them (its spots are used only then)
        public bool CanGive;            // offered by Give: a garage the save does not own
        public int Spots;               // spots in its garage(s), the parking included
    }

    /// A model Add can put in a garage.
    public sealed class VehiclesModel
    {
        public string Id, Name, Label, Class;
        public bool Owned;              // the save has one already
        public bool Special;            // Save Garage's special set (Rhino Tank, Pumper, '99 Stockade, Brigade, '20 Marshall)
        public bool Tested;             // a special a PS5 has shown (Rhino Tank, Brigade, '20 Marshall)
        public string Source;           // where its record comes from: native, shared (stock builds) or the donor save
    }

    /// What Read finds; Problem says why the garage part can't be used (the lists are then empty).
    public sealed class VehiclesState
    {
        public string Problem;
        public List<VehiclesCar> Cars = new List<VehiclesCar>();
        public List<VehiclesSpot> Spots = new List<VehiclesSpot>();
        public List<VehiclesProperty> Properties = new List<VehiclesProperty>();
        public List<VehiclesModel> Models = new List<VehiclesModel>();
        public int FreeSpots = -1;      // free spots Add can fill (parking spots not counted)
        public int Items = -1;          // rows in Lucia's inventory now
        public int ItemsMax = SaveVehicles.ItemMax;
        public int MaxVehicles = SaveVehicles.MaxVehicles;
        public int PropertiesOwned = -1; // the propertiesowned stat
        public const int AutosaveMax = 2080000;   // an edited Autosave (memory.dat) must stay at or under this many bytes
    }

    /// A car to add: the model (8 hex digits) and, optionally, the spot (a VehiclesSpot.Id or "<property>" for its first
    /// free spot) and the plate written in its record ("ABC DEF", "ABCDEF").
    public sealed class VehiclesAdd
    {
        public string Model, Spot, Plate;
    }

    /// A plate change: the car's record id, the plate Read showed and the new one.
    public sealed class VehiclesPlate
    {
        public string Key, From, To;
    }

    /// Upgrades for a parked car: its record id and any of "turbo", "transmission", "nitrous".
    public sealed class VehiclesUpgrade
    {
        public string Key;
        public List<string> Add = new List<string>();
    }

    /// The changes asked for; what is left empty stays as it was.
    public sealed class VehiclesEdit
    {
        public List<string> Give = new List<string>();                 // property ids to give
        public List<VehiclesAdd> Add = new List<VehiclesAdd>();
        public List<VehiclesPlate> Plates = new List<VehiclesPlate>();
        public List<VehiclesUpgrade> Upgrades = new List<VehiclesUpgrade>();
        public List<string> Remove = new List<string>();               // cars to take out: a record id or a spot id
        public bool Ledger = true;                                     // write the bank's purchase line for a garage sold

        public bool Any
        {
            get
            {
                return (Give != null && Give.Count > 0) || (Add != null && Add.Count > 0) || (Plates != null && Plates.Count > 0)
                    || (Upgrades != null && Upgrades.Count > 0) || (Remove != null && Remove.Count > 0);
            }
        }
    }

    public static class SaveVehicles
    {
        public const int ItemMax = 4422, MaxVehicles = 40;
        public static readonly string[] UpgradeNames = { "turbo", "transmission", "nitrous" };
        public static readonly string[] UpgradeLabels = { "Turbo", "Transmission", "Nitrous" };

        const uint SecInv = 0xd3f59a5e, SecVeh = 0x7e56d644, SecTrack = 0x39f9d084, SecLedger = 0x6296c122, SecStat = 0x0635cbd9,
                   SecComp = 0xdbf71c51, SecChal = 0x3000010d;
        const uint M32 = 0xffffffff, Lucia = 0xc0000002;
        const string KInvs = "$0x789bdd41", KInvId = "$0x3e226822", KMain = "$0xfc8f2620", KVeh = "$0x6ebbccb1",
                     KItems = "$0xabb1e011", KParents = "$0xd558e4da",
                     G = "$0xb4bfeab1", P = "$0xc5730137", I = "$0xbe8e255c", S = "$0x12ae4287", Q = "$0xe3fead7a", F = "$0x63b44f39",
                     VImpound = "$0x3ac987de", VPark = "$0xc63eb2eb", VSerial = "$0x851442d9", VB3 = "$0xb3d46c50", VA5 = "$0xa5a2cfed",
                     VKey = "$0xd65b1f97", VBits = "$0x28ce0fff", VOwner = "$0xfb1eff6a", VProp = "$0xb4ca9f4d", VRepair = "$0xa0481ea1",
                     VPreset = "$0xcba9e511", VX95 = "$0x953769aa", VRadio = "$0x6a775761",
                     KRecords = "$0x74b31be3", KRecId = "$0x1b60404d", KRecVer = "$0x68c27e33", KRecCrc = "$0x5405a4f4", KRecBytes = "$0x08ccb621",
                     LedgerChecking = "$0x1e1e8a08", KEntry = "$0x9d8e7980", KOwner = "$0x6d0bd92f", KBalance = "$0x818f6f6d";
        static readonly string[] Lists = { KMain, KVeh, "$0xc500ddf4", "$0x9098d12e", "$0x1085013f" };
        static readonly string[] LedgerLists = { "$0x92a8e532", LedgerChecking, "$0xf4a14422" };
        static readonly string[] MainCols = { G, P, I, S, Q, F };
        static readonly string[] VehCols = { G, P, I, S, Q, F, VImpound, VPark, VSerial, VB3, VA5, VKey, VBits, VOwner, VProp, VRepair, VPreset, VX95, VRadio };
        static readonly HashSet<string> BoolCols = new HashSet<string> { F, VX95 };
        const uint RealEstate = 0xbde010d8;
        const long RealEstateX706 = 6980245290434382473;
        const int LedgerCap = 100;

        static readonly uint PropertyStorage = H("property_storage"), ImpoundStorage = H("property_storage_impound"),
                             Exclusive = H("vehicle_storage_exclusive"), SProperty = H("slotid_property"),
                             SAmbient = H("slotid_garage_container_ambient"), SGarage = H("slotid_garage"),
                             STrunk = H("slotid_trunk"), SRegistration = H("slotid_registration");
        static readonly Dictionary<uint, int> Garages = new Dictionary<uint, int> { { H("garage_01"), 1 }, { H("garage_02"), 2 }, { H("garage_03"), 3 } };
        static readonly uint[] Spot = { H("slotid_vehicle_0"), H("slotid_vehicle_1"), H("slotid_vehicle_2") };
        const int ParkedBitsWithRecord = 48;                     // 32 | 16, parked and registered, as Save Garage adds a car
        const uint RegistrationItem = 0x1b0f3a0e;
        static readonly string[] WearKinds = { "bodywork", "engine", "interior", "wheels", "tires" };
        static readonly uint[] WearItems = { 0x7521f812, 0xf976a238, 0xd43ad209, 0x9b13bceb, 0x7e417c7c };
        static readonly HashSet<string> NoRegClasses = new HashSet<string> { "Aircraft", "Watercraft", "Trains", "Trailers" };
        static readonly HashSet<string> WearClasses = new HashSet<string> { "Coupes", "Muscle Cars", "Pickups", "SUVs", "Sedans", "Sports", "Supercars", "Vans", "Off-Road Vehicles" };
        const uint DefaultFooter = 2;
        const uint GuidGap = 1000;
        static readonly HashSet<string> ExperimentalKinds = new HashSet<string> { "safehouse", "story", "impound", "unavailable" };
        static readonly string[] UpgradeSlot = { "induction", "transmission", "boost" };
        static readonly uint[] UpgradeItem = { 0xd543d54b, 0xd82793df, H("vehiclemod_nitrous_boost_basic") };
        static readonly uint[] UpgradeWord = { 0x03b0dbd7, 0x20d4dd0a, H("nitrous_boost_basic") };

        const int PlateTag = 7, PlateLen = 8, PlateHalf = 3;
        const string PlateChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", Placeholder = "BOB  RU", DonorPlate = "SAV  GAR";
        static readonly Regex HexRe = new Regex("^(?:0x)?([0-9a-fA-F]{8})$");
        static readonly Regex SpotRe = new Regex("^(?:0x)?([0-9a-fA-F]{8})(?::(ambient))?(?::([0-9]))?$");
        static readonly Regex PlateRe = new Regex("^([A-Z0-9]+)(?: +([A-Z0-9]+))?$");
        static readonly Regex PlateBytesRe = new Regex("^[A-Z0-9 ]{8}$");

        static uint H(string s) { return SaveCodec.Joaat(s); }

        /// The exact-case joaat Save Garage uses for key names ("UnlockItemHashArray").
        static uint JE(string s)
        {
            uint h = 0;
            foreach (char c in s) { h += (byte)c; h += h << 10; h ^= h >> 6; }
            h += h << 3; h ^= h >> 11; return h + (h << 15);
        }

        static string K(uint h) { return "$0x" + h.ToString("x8"); }
        static string Hex(uint v) { return v.ToString("x8"); }
        static int S32(uint v) { return unchecked((int)v); }
        static long S64(ulong v) { return unchecked((long)v); }

        static SaveException Layout() { return new SaveException("the garages are not laid out as the game writes them; nothing written"); }
        static SaveException Damaged() { return new SaveException("Lucia's inventory looks damaged (a row twice or a parent missing); nothing written"); }
        static SaveException Failed() { return new SaveException("the edit did not read back exactly as planned; nothing written"); }

        // ================================================================ data tables

        sealed class ModelInfo { public string Name, Label, Class, GameClass, Tag; public uint Hash, Item; public int Trunk; }
        sealed class RecSrc { public uint Model, Spec, Header, Config, Preset, Crc; public string Kind, Source; public List<string> Upgrades; public byte[] Bytes; }
        sealed class Container { public uint Item, Slot, Garage; public int Off, GOff; }
        sealed class PropInfo { public uint Id, Storage, Section; public string Kind, Label; public List<Container> Containers; public long State; public bool Counted, Sold; }
        sealed class PageInfo { public uint Page; public int Cap; }

        static List<ModelInfo> models;
        static Dictionary<uint, ModelInfo> modelByHash, modelByItem;
        static Dictionary<uint, RecSrc> records;
        static List<PropInfo> props;
        static Dictionary<uint, PropInfo> propById;
        static List<string> pageOrder;
        static Dictionary<string, PageInfo> pages;
        static Dictionary<string, string> gameNames;
        static readonly object gate = new object();

        static void Init()
        {
            lock (gate)
            {
                if (models != null) return;
                var ms = new List<ModelInfo>();
                var byHash = new Dictionary<uint, ModelInfo>();
                var byItem = new Dictionary<uint, ModelInfo>();
                foreach (var line in SaveVehiclesData.Models)
                {
                    var f = line.Split('|');
                    var m = new ModelInfo { Name = f[0], Hash = X(f[1]), Item = X(f[2]), Label = f[3], Class = f[4], GameClass = f[5], Tag = f[6], Trunk = int.Parse(f[7], CultureInfo.InvariantCulture) };
                    ms.Add(m);
                    byHash[m.Hash] = m;
                    if (!byItem.ContainsKey(m.Item)) byItem[m.Item] = m;
                }
                var rs = new Dictionary<uint, RecSrc>();
                foreach (var line in SaveVehiclesData.Records)
                {
                    var f = line.Split('|');
                    rs[X(f[0])] = new RecSrc
                    {
                        Model = X(f[0]), Kind = f[1], Source = f[2], Spec = X(f[3]), Header = X(f[4]), Config = X(f[5]), Preset = X(f[6]), Crc = X(f[7]),
                        Upgrades = f[8].Length == 0 ? new List<string>() : f[8].Split(',').ToList(), Bytes = Convert.FromBase64String(f[9]),
                    };
                }
                var ps = new List<PropInfo>();
                foreach (var line in SaveVehiclesData.Properties)
                {
                    var f = line.Split('|');
                    var p = new PropInfo
                    {
                        Id = X(f[0]), Kind = f[1], Label = f[2], Storage = X(f[3]), Section = X(f[5]),
                        State = long.Parse(f[6], CultureInfo.InvariantCulture), Counted = f[7] == "1", Sold = f[8] == "1", Containers = new List<Container>(),
                    };
                    if (f[4].Length > 0)
                        foreach (var c in f[4].Split(';'))
                        {
                            var x = c.Split(',');
                            p.Containers.Add(new Container { Item = X(x[0]), Slot = X(x[1]), Off = int.Parse(x[2], CultureInfo.InvariantCulture), Garage = X(x[3]), GOff = int.Parse(x[4], CultureInfo.InvariantCulture) });
                        }
                    ps.Add(p);
                }
                var po = new List<string>();
                var pg = new Dictionary<string, PageInfo>();
                foreach (var line in SaveVehiclesData.Pages)
                {
                    var f = line.Split('|');
                    po.Add(f[0]);
                    pg[f[0]] = new PageInfo { Page = X(f[1]), Cap = int.Parse(f[2], CultureInfo.InvariantCulture) };
                }
                var gn = new Dictionary<string, string>();
                foreach (var line in SaveVehiclesData.GameNames) { var f = line.Split('|'); gn[f[0]] = f[1]; }
                records = rs; props = ps; propById = ps.ToDictionary(x => x.Id); pageOrder = po; pages = pg; gameNames = gn;
                modelByHash = byHash; modelByItem = byItem; models = ms;
            }
        }

        static uint X(string s) { return uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture); }

        static string ModelLabel(uint mh)
        {
            ModelInfo m;
            return modelByHash.TryGetValue(mh, out m) ? (m.Label.Length > 0 ? m.Label : m.Name.Length > 0 ? m.Name : Hex(mh)) : Hex(mh);
        }

        static string PropertyLabel(uint pid)
        {
            PropInfo p;
            if (propById.TryGetValue(pid, out p) && p.Label.Length > 0) return p.Label;
            return (p != null && (p.Kind == "garage" || p.Kind == "unavailable") ? "Garage " : "Property ") + Hex(pid);
        }

        static bool IsSpecial(uint mh) { return Array.IndexOf(SaveVehiclesData.Special, mh) >= 0; }

        /// The record a model is added with, or null (the table holds the one Save Garage's _donor picks).
        static RecSrc Donor(uint mh) { RecSrc r; return records.TryGetValue(mh, out r) ? r : null; }

        /// "donor" or "none" for an add with record "auto" (garage._record_mode).
        static string RecordMode(uint mh)
        {
            var d = Donor(mh);
            if (modelByHash[mh].Tag == "garage_seen") return d != null ? "donor" : "none";
            return d != null && (d.Source == "native" || d.Upgrades.Count == 0) ? "donor" : "none";
        }

        // ================================================================ JSON helpers

        static string Tok(string t, JNode n) { return t.Substring(n.Start, n.End - n.Start); }
        static bool IsBool(JNode n) { return n != null && (n.Num == "true" || n.Num == "false"); }
        static bool IsInt(JNode n) { return SaveMore.IsInt(n); }

        static long L(JNode n)
        {
            long v;
            if (!IsInt(n) || !long.TryParse(n.Num, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) throw Layout();
            return v;
        }

        /// The low 64 bits of an integer token of any size, as Python's x & 0xffffffffffffffff (two's complement for a
        /// negative one); a token that is not an integer is refused as a layout the editor doesn't know.
        static ulong Low64(string tok)
        {
            if (tok == null || tok.Length == 0) throw Layout();
            int i = tok[0] == '-' ? 1 : 0;
            if (i == tok.Length) throw Layout();
            ulong v = 0;
            for (; i < tok.Length; i++)
            {
                char c = tok[i];
                if (c < '0' || c > '9') throw Layout();
                v = unchecked(v * 10 + (ulong)(c - '0'));
            }
            return tok[0] == '-' ? unchecked(0UL - v) : v;
        }

        /// The low 32 bits of an integer token, as Python's x & 0xffffffff (any size).
        static uint Low32(string tok) { return (uint)(Low64(tok) & M32); }

        static List<string> KeysInOrder(JNode obj)
        {
            if (obj == null || obj.Obj == null) throw Layout();
            return obj.Obj.OrderBy(kv => kv.Value.Start).Select(kv => kv.Key).ToList();
        }

        /// The values of a column: a bare list of bools, or a {"$content":..,"$data":[ints]} object (garage._column).
        static List<JNode> Column(JNode x, bool bools)
        {
            if (x == null) throw Layout();
            if (bools)
            {
                if (x.Arr == null || !x.Arr.All(IsBool)) throw Layout();
                return x.Arr;
            }
            if (x.Obj == null || x.Obj.Keys.Any(k => k != "$content" && k != "$data")) throw Layout();
            var d = x["$data"];
            if (d == null) return new List<JNode>();
            if (d.Arr == null || !d.Arr.All(IsInt)) throw Layout();
            return d.Arr;
        }

        /// The integers of a typed array (or nothing), as Python's (obj.get(k) or {}).get('$data', []).
        static IEnumerable<string> DataInts(JNode x)
        {
            if (x == null || x.Obj == null) yield break;
            var d = x["$data"];
            if (d == null || d.Arr == null) yield break;
            foreach (var n in d.Arr) if (IsInt(n)) yield return n.Num;
        }

        static JNode Parse(string t)
        {
            try { int p = 0; return JNode.Parse(t, ref p); }
            catch (Exception) { throw Layout(); }
        }

        static string SectionText(byte[] jsav, uint sec)
        {
            var j = SaveMoney.Load(jsav);
            return SaveMoney.Text(j, SaveMoney.Section(j, sec));
        }

        static byte[] Put(byte[] jsav, uint sec, string text)
        {
            var j = SaveMoney.Load(jsav);
            int si = SaveMoney.Section(j, sec);
            if (SaveMoney.Text(j, si) == text) return jsav;
            return SaveMoney.Replace(j, si, text);
        }

        sealed class Splice { public int Start, End; public string Value; }

        static string ApplySplices(string t, List<Splice> eds)
        {
            var sorted = eds.OrderByDescending(e => e.Start).ThenByDescending(e => e.End).ToList();
            for (int i = 1; i < sorted.Count; i++)
                if (sorted[i].End > sorted[i - 1].Start || (sorted[i].Start == sorted[i - 1].Start)) throw Failed();
            var sb = new StringBuilder(t);
            foreach (var e in sorted) { sb.Remove(e.Start, e.End - e.Start); sb.Insert(e.Start, e.Value); }
            return sb.ToString();
        }

        /// An append to a column, as Save Garage makes it: a bare list or a typed array's $data, or a "$data" added.
        static Splice Append(JNode col, IList<string> toks)
        {
            var j = string.Join(",", toks);
            if (col.Arr != null) return new Splice { Start = col.End - 1, End = col.End - 1, Value = (col.Arr.Count > 0 ? "," : "") + j };
            var d = col["$data"];
            if (d != null) return new Splice { Start = d.End - 1, End = d.End - 1, Value = (d.Arr.Count > 0 ? "," : "") + j };
            if (col.Obj == null || col.Obj.Count == 0) throw Failed();
            return new Splice { Start = col.End - 1, End = col.End - 1, Value = ",\"$data\":[" + j + "]" };
        }

        static List<JNode> Vals(JNode col)
        {
            if (col == null) return new List<JNode>();
            if (col.Arr != null) return col.Arr;
            var d = col["$data"];
            return d != null && d.Arr != null ? d.Arr : new List<JNode>();
        }

        // ================================================================ the inventory (garage._view)

        sealed class Row
        {
            public int List, Pos, Parent;
            public long Guid, ParentGuid;
            public uint Item, Slot;
            public Dictionary<string, JNode> Cols = new Dictionary<string, JNode>();
            public long C(string k) { return L(Cols[k]); }
        }

        sealed class Cont { public Row Row, Garage; public int NGarages; }
        sealed class Owned { public Row Row; public List<Cont> Containers = new List<Cont>(); public bool ShapeOk; }

        sealed class View
        {
            public string Text;
            public JNode Root, InvList, Inv;
            public List<Row> Rows = new List<Row>();
            public List<long> Items = new List<long>(), Parents = new List<long>();
            public Dictionary<long, Row> ByGuid = new Dictionary<long, Row>();
            public Dictionary<long, List<Row>> Kids = new Dictionary<long, List<Row>>();
            public Row Storage, Impound, Excl;
            public List<uint> OwnedOrder = new List<uint>();
            public Dictionary<uint, Owned> Owned = new Dictionary<uint, Owned>();
            public List<Row> Vehicles = new List<Row>();
            public uint OwnHi;
            public List<Row> KidsOf(long g) { List<Row> k; return Kids.TryGetValue(g, out k) ? k : new List<Row>(); }
            public Row By(long g) { Row r; return ByGuid.TryGetValue(g, out r) ? r : null; }
        }

        static View MakeView(string t)
        {
            var v = new View { Text = t, Root = Parse(t) };
            var pl = SaveMoney.Path(v.Root, SaveMore.Code, K(SecInv));
            v.InvList = pl != null ? pl[KInvs] : null;
            if (v.InvList == null || v.InvList.Arr == null || v.InvList.Arr.Count == 0 || v.InvList.Arr[0].Obj == null) throw Layout();
            var inv = v.Inv = v.InvList.Arr[0];
            foreach (var k in new[] { KInvId }.Concat(Lists).Concat(new[] { KItems, KParents })) if (inv[k] == null) throw Layout();
            if (!IsInt(inv[KInvId]) || Low32(inv[KInvId].Num) != Lucia) throw Layout();
            if (!KeysInOrder(inv[KMain]).SequenceEqual(MainCols) || !KeysInOrder(inv[KVeh]).SequenceEqual(VehCols)) throw Layout();
            for (int li = 1; li <= Lists.Length; li++)
            {
                var obj = inv[Lists[li - 1]];
                if (obj == null || obj.Obj == null || MainCols.Any(k => obj[k] == null)) throw Layout();
                var cols = new Dictionary<string, List<JNode>>();
                foreach (var kv in obj.Obj)
                {
                    if (MainCols.Contains(kv.Key) || li <= 2) cols[kv.Key] = Column(kv.Value, BoolCols.Contains(kv.Key));
                    else if (kv.Value.Arr != null) cols[kv.Key] = kv.Value.Arr;
                    else if (kv.Value.Obj != null && (kv.Value["$data"] == null || kv.Value["$data"].Arr != null)) cols[kv.Key] = Vals(kv.Value);
                    else throw Layout();
                }
                int n = cols[G].Count;
                if (cols.Values.Any(c => c.Count != n)) throw Layout();
                for (int i = 0; i < n; i++)
                {
                    var r = new Row { List = li, Pos = i, Guid = L(cols[G][i]), Item = Low32(cols[I][i].Num), Slot = Low32(cols[S][i].Num) };
                    long par = L(cols[P][i]);
                    r.Parent = par < 0 || par > int.MaxValue ? -1 : (int)par;
                    if (li == 2) foreach (var k in VehCols) r.Cols[k] = cols[k][i];
                    else { r.Cols[Q] = cols[Q][i]; r.Cols[F] = cols[F][i]; }
                    v.Rows.Add(r);
                }
            }
            v.Items = Column(inv[KItems], false).Select(L).ToList();
            v.Parents = Column(inv[KParents], false).Select(L).ToList();
            if (v.Items.Count == 0 || v.Parents.Count == 0 || !v.Rows.Any(r => r.List == 1)) throw Layout();
            if (v.Rows.Select(r => r.Guid).Distinct().Count() != v.Rows.Count || v.Parents.Distinct().Count() != v.Parents.Count) throw Damaged();
            var want = v.Rows.Select(r => ((long)r.Pos << 4) + r.List).OrderBy(x => x).ToList();
            if (!v.Items.OrderBy(x => x).SequenceEqual(want)) throw Damaged();
            foreach (var r in v.Rows) v.ByGuid[r.Guid] = r;
            var used = new HashSet<int>();
            foreach (var r in v.Rows)
            {
                if (r.Parent < 0 || r.Parent >= v.Parents.Count || !v.ByGuid.ContainsKey(v.Parents[r.Parent])) throw Damaged();
                used.Add(r.Parent);
                r.ParentGuid = v.Parents[r.Parent];
            }
            if (used.Count != v.Parents.Count) throw Damaged();
            foreach (var r in v.Rows)
            {
                List<Row> k;
                if (!v.Kids.TryGetValue(r.ParentGuid, out k)) v.Kids[r.ParentGuid] = k = new List<Row>();
                k.Add(r);
            }
            Func<uint, Row> one = item =>
            {
                var x = v.Rows.Where(r => r.List == 1 && r.Item == item).ToList();
                if (x.Count != 1) throw Layout();
                return x[0];
            };
            v.Storage = one(PropertyStorage); v.Impound = one(ImpoundStorage); v.Excl = one(Exclusive);
            foreach (var r in v.Rows)
            {
                if (r.List != 1 || r.Slot != SProperty || (r.ParentGuid != v.Storage.Guid && r.ParentGuid != v.Impound.Guid)) continue;
                var o = new Owned { Row = r };
                foreach (var c in v.KidsOf(r.Guid).OrderBy(x => x.Guid))
                {
                    var gars = v.KidsOf(c.Guid).Where(g => g.List == 1).ToList();
                    o.Containers.Add(new Cont { Row = c, Garage = gars.Count == 1 ? gars[0] : null, NGarages = gars.Count });
                }
                PropInfo known;
                o.ShapeOk = propById.TryGetValue(r.Item, out known) && o.Containers.Count == known.Containers.Count;
                for (int i = 0; o.ShapeOk && i < o.Containers.Count; i++)
                {
                    var c = o.Containers[i]; var kc = known.Containers[i];
                    uint gi = c.Garage != null ? c.Garage.Item : 0;
                    if (c.Row.Item != kc.Item || c.Row.Slot != kc.Slot || gi != kc.Garage || c.NGarages != (kc.Garage != 0 ? 1 : 0)) o.ShapeOk = false;
                }
                if (!v.Owned.ContainsKey(r.Item)) v.OwnedOrder.Add(r.Item);
                v.Owned[r.Item] = o;
            }
            v.Vehicles = v.Rows.Where(r => r.List == 2).ToList();
            v.OwnHi = (uint)((ulong)v.Storage.Guid >> 32);
            return v;
        }

        // ================================================================ what else the edit reads (garage._context)

        sealed class Hit { public int Section; public uint Hash; public int Pos; public long State; }

        sealed class Ctx
        {
            public HashSet<ulong> Guids = new HashSet<ulong>();
            public HashSet<uint> Serials = new HashSet<uint>(), Keys = new HashSet<uint>(), Records = new HashSet<uint>(), Tracked = new HashSet<uint>();
            public Dictionary<uint, List<Hit>> Unlock = new Dictionary<uint, List<Hit>>();
        }

        static Ctx MakeContext(byte[] jsav, View v)
        {
            var c = new Ctx();
            foreach (var inv in v.InvList.Arr)
            {
                if (inv.Obj == null) continue;
                foreach (var key in Lists)
                {
                    var obj = inv[key];
                    if (obj == null || obj.Obj == null) continue;
                    foreach (var x in DataInts(obj[G])) c.Guids.Add(Low64(x));
                    if (key == KVeh)
                    {
                        foreach (var x in DataInts(obj[VSerial])) c.Serials.Add(Low32(x));
                        foreach (var x in DataInts(obj[VKey])) c.Keys.Add(Low32(x));
                    }
                }
                foreach (var x in DataInts(inv[KParents])) c.Guids.Add(Low64(x));
            }
            var recs = RecordList(Parse(SectionText(jsav, SecVeh)));
            foreach (var r in recs.Arr)
            {
                if (r.Obj == null || !IsInt(r[KRecId])) throw Layout();
                c.Records.Add(Low32(r[KRecId].Num));
            }
            try { AllInts(Parse(SectionText(jsav, SecTrack)), c.Tracked); }
            catch (SaveException) { }
            var j = SaveMoney.Load(jsav);
            string kIds = K(JE("UnlockItemHashArray")), kStates = K(JE("UnlockItemPackedDataArray"));
            for (int n = 0; n < j.Count; n++)
            {
                var t = SaveMoney.Text(j, n);
                if (t.IndexOf(kIds, StringComparison.Ordinal) < 0) continue;
                List<string> st;
                List<uint> ids;
                try
                {
                    int p = 0;
                    var pl = SaveMoney.Path(JNode.Parse(t, ref p), SaveMore.Code, K(j.Ents[n][0]));
                    if (pl == null || pl[kIds] == null || pl[kStates] == null || pl[kIds].Obj == null || pl[kStates].Obj == null) continue;
                    if (Vals(pl[kIds]).Any(x => x.Num == null)) continue;
                    ids = Vals(pl[kIds]).Select(x => Low32(x.Num)).ToList();     // a list that isn't integers is skipped, as Save Garage skips it
                    st = Vals(pl[kStates]).Select(x => x.Num).ToList();
                }
                catch (Exception) { continue; }
                if (ids.Count != st.Count) continue;
                for (int i = 0; i < ids.Count; i++)
                {
                    uint id = ids[i];
                    long s;
                    if (!propById.ContainsKey(id)) continue;
                    if (st[i] == null || !long.TryParse(st[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out s)) continue;
                    List<Hit> hs;
                    if (!c.Unlock.TryGetValue(id, out hs)) c.Unlock[id] = hs = new List<Hit>();
                    hs.Add(new Hit { Section = n, Hash = j.Ents[n][0], Pos = i, State = s });
                }
            }
            return c;
        }

        static void AllInts(JNode n, HashSet<uint> o)
        {
            if (n == null) return;
            if (n.Obj != null) { foreach (var x in n.Obj.Values) AllInts(x, o); return; }
            if (n.Arr != null) { foreach (var x in n.Arr) AllInts(x, o); return; }
            if (IsInt(n)) o.Add(Low32(n.Num));
        }

        static JNode RecordList(JNode root)
        {
            var r = SaveMoney.Path(root, SaveMore.Code, K(SecVeh), KRecords);
            if (r == null || r.Arr == null) throw Layout();
            return r;
        }

        // ================================================================ garages and spots

        sealed class Gar { public uint Pid, Item; public string Kind; public bool Ambient; public int Capacity, GOff; public Row Row; }

        static string SpotKey(uint pid, bool ambient, int k) { return Hex(pid) + (ambient ? ":ambient:" : ":") + k; }

        /// Every garage the save owns (and the planned gives' last), impound lots and properties off their layout left out.
        static List<Gar> OwnedGarages(View v, IEnumerable<uint> planned)
        {
            var o = new List<Gar>();
            foreach (var pid in v.OwnedOrder)
            {
                var ow = v.Owned[pid];
                PropInfo p;
                if (!propById.TryGetValue(pid, out p) || !ow.ShapeOk || p.Kind == "impound") continue;
                foreach (var c in ow.Containers)
                {
                    if (c.Garage == null || !Garages.ContainsKey(c.Garage.Item)) continue;
                    o.Add(new Gar { Pid = pid, Kind = p.Kind, Ambient = c.Row.Slot == SAmbient, Capacity = Garages[c.Garage.Item], Row = c.Garage, Item = c.Garage.Item });
                }
            }
            foreach (var pid in planned)
            {
                var p = propById[pid];
                if (p.Kind == "impound") continue;
                foreach (var c in p.Containers)
                    if (Garages.ContainsKey(c.Garage))
                        o.Add(new Gar { Pid = pid, Kind = p.Kind, Ambient = c.Slot == SAmbient, Capacity = Garages[c.Garage], Item = c.Garage, GOff = c.GOff });
            }
            return o;
        }

        /// The spots taken: a vehicle under that garage on that spot, or one outside the garages (an edition car) naming them.
        static HashSet<string> Taken(View v)
        {
            var t = new HashSet<string>();
            foreach (var r in v.Vehicles)
            {
                var par = v.By(r.ParentGuid);
                int k = Array.IndexOf(Spot, r.Slot);
                if (par != null && par.Slot == SGarage)
                {
                    var cont = v.By(par.ParentGuid);
                    var prop = cont != null ? v.By(cont.ParentGuid) : null;
                    if (prop != null && k >= 0) t.Add(SpotKey(prop.Item, cont.Slot == SAmbient, k));
                }
                else
                {
                    uint pid = (uint)(r.C(VProp) & M32);
                    int pk = Array.IndexOf(Spot, (uint)(r.C(VPark) & M32));
                    if (pid != 0 && pk >= 0) { t.Add(SpotKey(pid, false, pk)); t.Add(SpotKey(pid, true, pk)); }
                }
            }
            return t;
        }

        sealed class Place { public string Where; public uint Pid; public bool Ambient; public int K = -1; public bool HasSpot { get { return K >= 0; } } }

        /// Where a vehicle row is (garage._locate_vehicle).
        static Place Locate(View v, Row r, HashSet<string> mainGarage)
        {
            var par = v.By(r.ParentGuid);
            int k = Array.IndexOf(Spot, r.Slot);
            if (par != null && par.Slot == SGarage)
            {
                var cont = v.By(par.ParentGuid);
                var prop = cont != null ? v.By(cont.ParentGuid) : null;
                PropInfo p;
                if (prop != null && propById.TryGetValue(prop.Item, out p) && p.Kind == "impound") return new Place { Where = "impound" };
                if (prop != null && k >= 0) return new Place { Where = "garage", Pid = prop.Item, Ambient = cont.Slot == SAmbient, K = k };
                return new Place { Where = "garage" };
            }
            if (par == v.Excl)
            {
                uint pid = (uint)(r.C(VProp) & M32);
                int pk = Array.IndexOf(Spot, (uint)(r.C(VPark) & M32));
                if (pid != 0 && pk >= 0)
                    return new Place { Where = "exclusive", Pid = pid, Ambient = !mainGarage.Contains(Hex(pid) + "/0") && mainGarage.Contains(Hex(pid) + "/1"), K = pk };
                return new Place { Where = "exclusive" };
            }
            return new Place { Where = r.C(VImpound) != 0 ? "impound" : "storage" };
        }

        static HashSet<string> MainGarage(View v)
        {
            return new HashSet<string>(OwnedGarages(v, new uint[0]).Select(g => Hex(g.Pid) + "/" + (g.Ambient ? 1 : 0)));
        }

        // ================================================================ records and plates

        static uint U32(byte[] b, int o) { return BitConverter.ToUInt32(b, o); }

        static readonly uint[] CrcTable = MakeCrc();
        static uint[] MakeCrc()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }
        static uint Crc32(byte[] b)
        {
            uint c = 0xffffffff;
            foreach (var x in b) c = CrcTable[(c ^ x) & 0xff] ^ (c >> 8);
            return c ^ 0xffffffff;
        }

        sealed class Tlv { public uint Tag, Len, Flag; public int Off; }

        /// The TLVs of a record in the layout every game-written record has, or null (garage.record_tlvs).
        static List<Tlv> RecordTlvs(byte[] raw)
        {
            if (raw.Length < 54 || U32(raw, 0) != raw.Length || U32(raw, 4) != 0 || U32(raw, 8) != 10 || U32(raw, 12) != 1) return null;
            long pos = 42 + 4L * BitConverter.ToUInt16(raw, 38);
            var o = new List<Tlv>();
            while (pos + 12 <= raw.Length)
            {
                uint tag = U32(raw, (int)pos), n = U32(raw, (int)pos + 4), flag = U32(raw, (int)pos + 8);
                if (tag == M32) return pos + 12 == raw.Length && flag == 0 ? o : null;
                if (tag < 1 || tag > 9 || pos + 12 + n > raw.Length - 12) return null;
                o.Add(new Tlv { Tag = tag, Off = (int)pos + 12, Len = n, Flag = flag });
                pos += 12 + n;
            }
            return null;
        }

        /// (garage form?, offset) of a record's one 8-byte plate, or null (garage.record_plate).
        static int RecordPlate(byte[] raw, out bool garageForm)
        {
            garageForm = false;
            var tlvs = RecordTlvs(raw);
            if (tlvs == null) return -1;
            var plate = tlvs.Where(x => x.Tag == PlateTag).ToList();
            if (plate.Count != 1 || plate[0].Len != PlateLen || plate[0].Flag != 0) return -1;
            garageForm = tlvs.Count == 1;
            return plate[0].Off;
        }

        static uint[] RecordWords(byte[] raw)
        {
            if (RecordTlvs(raw) == null) return null;
            uint tag = U32(raw, 26), n = U32(raw, 30), flag = U32(raw, 34), wc = U32(raw, 38);
            if (tag != 1 || flag != 0 || n != 4L * wc + 4 || 42 + 4L * wc > raw.Length - 12) return null;
            var w = new uint[wc];
            for (int i = 0; i < wc; i++) w[i] = U32(raw, 42 + 4 * i);
            return w;
        }

        /// The record with words appended to its tag-1 list, lengths and count put right (garage.record_add_words).
        static byte[] RecordAddWords(byte[] raw, IEnumerable<uint> add)
        {
            var words = RecordWords(raw);
            bool gf; int p0 = RecordPlate(raw, out gf);
            if (words == null || p0 < 0) throw Failed();
            var have = new HashSet<uint>(words);
            var extra = new List<uint>();
            foreach (var w in add) if (!have.Contains(w) && !extra.Contains(w)) extra.Add(w);
            if (extra.Count == 0) return raw;
            int wc2 = words.Length + extra.Count;
            if (wc2 > 0xffff) throw Failed();
            int cut = 42 + 4 * words.Length;
            var o = new byte[raw.Length + 4 * extra.Count];
            Array.Copy(raw, 0, o, 0, cut);
            for (int i = 0; i < extra.Count; i++) BitConverter.GetBytes(extra[i]).CopyTo(o, cut + 4 * i);
            Array.Copy(raw, cut, o, cut + 4 * extra.Count, raw.Length - cut);
            BitConverter.GetBytes((uint)o.Length).CopyTo(o, 0);
            BitConverter.GetBytes((uint)(4 * wc2 + 4)).CopyTo(o, 30);
            BitConverter.GetBytes((uint)wc2).CopyTo(o, 38);
            bool gf2; int p2 = RecordPlate(o, out gf2);
            var w2 = RecordWords(o);
            if (p2 < 0 || w2 == null || !w2.SequenceEqual(words.Concat(extra)) || gf2 != gf || p2 != p0 + 4 * extra.Count
                || !Sub(o, p2, PlateLen).SequenceEqual(Sub(raw, p0, PlateLen))) throw Failed();
            return o;
        }

        static byte[] Sub(byte[] b, int at, int n) { var o = new byte[n]; Array.Copy(b, at, o, 0, n); return o; }

        /// A plate's 8 bytes as the game shows them, or null for the placeholder and bytes no plate has.
        static string PlateText(byte[] b8)
        {
            var s = Encoding.GetEncoding(28591).GetString(b8);
            if (s.TrimEnd(' ', '\0') == Placeholder || !PlateBytesRe.IsMatch(s)) return null;
            var t = s.TrimEnd(' ');
            return t.Length > 0 ? t : null;
        }

        /// The 8 bytes of a plate the player wrote, laid out as the game lays plates out (garage.plate_bytes).
        static byte[] PlateBytes(string text)
        {
            if (text == null) throw new SaveException("a plate must be text");
            if (text.Any(c => PlateChars.IndexOf(c) < 0 && c != ' ')) throw new SaveException("a plate takes A-Z, 0-9 and the space between its halves only");
            var m = PlateRe.Match(text);
            if (!m.Success) throw new SaveException("a plate is one or two groups of letters and digits, no space at either end");
            string left = m.Groups[1].Value, right = m.Groups[2].Success ? m.Groups[2].Value : null;
            if (right == null)
            {
                if (left.Length > 2 * PlateHalf) throw new SaveException("a plate holds at most 3 characters on each side of the emblem");
                var s = left;
                left = s.Length > PlateHalf ? s.Substring(0, s.Length - PlateHalf) : "";
                right = s.Length > PlateHalf ? s.Substring(s.Length - PlateHalf) : s;
            }
            if (left.Length > PlateHalf || right.Length > PlateHalf) throw new SaveException("a plate holds at most 3 characters on each side of the emblem");
            if (right.Length < PlateHalf || left.Length == 0)
                throw new SaveException("a plate needs 3 characters right of the emblem and at least 1 left of it (the game ignores a plate ending in a blank)");
            var b = Encoding.ASCII.GetBytes(left.PadRight(PlateHalf) + new string(' ', PlateLen - 2 * PlateHalf) + right.PadRight(PlateHalf));
            if (Encoding.ASCII.GetString(b).TrimEnd(' ', '\0') == Placeholder) throw new SaveException("that is the game's placeholder plate");
            return b;
        }

        /// A record's bytes when it is {id, version 1, crc, bytes} as the game writes it, with a right CRC-32; else null.
        static byte[] RecordRaw(JNode rec)
        {
            if (rec == null || rec.Obj == null || rec.Obj.Count != 4 || rec[KRecId] == null || rec[KRecVer] == null || rec[KRecCrc] == null || rec[KRecBytes] == null) return null;
            if (rec[KRecVer].Num != "1" || !IsInt(rec[KRecId]) || !IsInt(rec[KRecCrc])) return null;
            var x = rec[KRecBytes];
            if (x.Obj == null || x["$content"] == null || x["$content"].Str != "char_array" || x["$data"] == null || x["$data"].Arr == null) return null;
            var d = x["$data"].Arr;
            var raw = new byte[d.Count];
            for (int i = 0; i < d.Count; i++)
            {
                int b;
                if (!IsInt(d[i]) || !int.TryParse(d[i].Num, NumberStyles.None, CultureInfo.InvariantCulture, out b) || b > 255) return null;
                raw[i] = (byte)b;
            }
            return Crc32(raw) == Low32(rec[KRecCrc].Num) ? raw : null;
        }

        sealed class CarPlate { public uint Key; public int Index = -1; public string Plate, Why; public int Offset = -1; public byte[] Old; public bool Reverts; }

        /// For every vehicle of inventory 0: the plate the save holds for a car parked in a garage spot, and why it can't
        /// be changed (garage._plates).
        static Dictionary<long, CarPlate> Plates(View v, List<JNode> recs)
        {
            var byId = new Dictionary<uint, List<int>>();
            for (int i = 0; i < recs.Count; i++)
                if (recs[i].Obj != null && IsInt(recs[i][KRecId]))
                {
                    uint id = Low32(recs[i][KRecId].Num);
                    List<int> l;
                    if (!byId.TryGetValue(id, out l)) byId[id] = l = new List<int>();
                    l.Add(i);
                }
            var refs = KeyRefs(v);
            var o = new Dictionary<long, CarPlate>();
            foreach (var r in v.Vehicles)
            {
                uint key = (uint)(r.C(VKey) & M32);
                var car = new CarPlate { Key = key };
                o[r.Guid] = car;
                var par = v.By(r.ParentGuid);
                var cont = par != null && par.Slot == SGarage ? v.By(par.ParentGuid) : null;
                var prop = cont != null ? v.By(cont.ParentGuid) : null;
                if (key == 0) { car.Why = "no_record"; continue; }
                PropInfo pi;
                if (prop == null || cont.Slot == SAmbient || Array.IndexOf(Spot, r.Slot) < 0 || (propById.TryGetValue(prop.Item, out pi) && pi.Kind == "impound"))
                { car.Why = "not_parked"; continue; }
                int rc; refs.TryGetValue(key, out rc);
                if (rc != 1 || !byId.ContainsKey(key) || byId[key].Count != 1) { car.Why = "shared"; continue; }
                car.Index = byId[key][0];
                var raw = RecordRaw(recs[car.Index]);
                ModelInfo m;
                modelByItem.TryGetValue(r.Item, out m);
                bool gf = false;
                int off = raw != null ? RecordPlate(raw, out gf) : -1;
                if (off < 0 || m == null || m.Name.Length == 0 || U32(raw, 16) != H(m.Name + "_base_spec")) { car.Why = "layout"; continue; }
                car.Offset = off; car.Old = Sub(raw, off, PlateLen);
                car.Plate = PlateText(car.Old);
                car.Why = !gf ? "street_record" : car.Plate == null ? "no_plate" : null;
                car.Reverts = car.Why == null && (car.Old[PlateLen - 1] == (byte)' ' || car.Old[PlateLen - 1] == 0);
            }
            return o;
        }

        /// How many vehicle rows (every inventory) use each SaveKey.
        static Dictionary<uint, int> KeyRefs(View v)
        {
            var refs = new Dictionary<uint, int>();
            foreach (var inv in v.InvList.Arr)
            {
                var obj = inv.Obj != null ? inv[KVeh] : null;
                if (obj == null || obj.Obj == null) continue;
                foreach (var x in DataInts(obj[VKey]))
                {
                    uint k = Low32(x);
                    if (k == 0) continue;
                    int c; refs.TryGetValue(k, out c); refs[k] = c + 1;
                }
            }
            return refs;
        }

        sealed class CarUp
        {
            public uint Key; public int Index = -1; public ModelInfo Model; public string Why;
            public List<int> Installed = new List<int>(), CanAdd = new List<int>(), Blocked = new List<int>();
            public uint[] SlotHash = new uint[3]; public bool[] HasItem = new bool[3], HasWord = new bool[3];
        }

        /// Per vehicle: the upgrades a parked car with a garage-form record has and can take (garage._upgrades).
        static Dictionary<long, CarUp> Upgrades(View v, List<JNode> recs, Dictionary<long, CarPlate> cars)
        {
            var o = new Dictionary<long, CarUp>();
            foreach (var r in v.Vehicles)
            {
                CarPlate car;
                if (!cars.TryGetValue(r.Guid, out car)) car = new CarPlate { Why = "layout" };
                ModelInfo m;
                modelByItem.TryGetValue(r.Item, out m);
                var e = new CarUp { Key = car.Key, Index = car.Index, Model = m, Why = car.Why == null || car.Why == "no_plate" ? null : car.Why };
                o[r.Guid] = e;
                if (e.Why != null) continue;
                var raw = RecordRaw(recs[car.Index]);
                var words = raw != null ? RecordWords(raw) : null;
                if (words == null || m == null || m.Name.Length == 0) { e.Why = "layout"; continue; }
                var kids = v.KidsOf(r.Guid);
                for (int u = 0; u < 3; u++)
                {
                    uint slot = H("slotid_vmod_" + m.Name + "_base_" + UpgradeSlot[u]);
                    var items = kids.Where(c => c.Slot == slot).Select(c => c.Item).ToList();
                    e.SlotHash[u] = slot; e.HasItem[u] = items.Contains(UpgradeItem[u]); e.HasWord[u] = words.Contains(UpgradeWord[u]);
                    if (items.Any(x => x != UpgradeItem[u])) e.Blocked.Add(u);
                    else if (e.HasWord[u]) e.Installed.Add(u);
                    else e.CanAdd.Add(u);
                }
            }
            return o;
        }

        // ================================================================ read

        public static VehiclesState Read(byte[] jsav)
        {
            var s = new VehiclesState();
            try
            {
                Init();
                View v = null;
                Ctx ctx = null;
                try { v = MakeView(SectionText(jsav, SecInv)); ctx = MakeContext(jsav, v); }
                catch (SaveException e) { s.Problem = e.Message; v = null; }
                var ownedModels = new HashSet<uint>();
                if (v != null)
                {
                    var taken = Taken(v);
                    s.Items = v.Items.Count;
                    var mg = MainGarage(v);
                    Dictionary<long, CarPlate> cars = new Dictionary<long, CarPlate>();
                    Dictionary<long, CarUp> ups = new Dictionary<long, CarUp>();
                    try
                    {
                        var recs = RecordList(Parse(SectionText(jsav, SecVeh))).Arr;
                        cars = Plates(v, recs);
                        ups = Upgrades(v, recs, cars);
                    }
                    catch (Exception) { }
                    foreach (var r in v.Vehicles)
                    {
                        ModelInfo m;
                        modelByItem.TryGetValue(r.Item, out m);
                        if (m != null) ownedModels.Add(m.Hash);
                        var at = Locate(v, r, mg);
                        uint prop = (uint)(r.C(VProp) & M32);
                        CarPlate cp; CarUp cu;
                        cars.TryGetValue(r.Guid, out cp); ups.TryGetValue(r.Guid, out cu);
                        var c = new VehiclesCar
                        {
                            Model = m != null ? Hex(m.Hash) : null, Label = m != null ? ModelLabel(m.Hash) : Hex(r.Item), Where = at.Where,
                            Property = at.HasSpot ? Hex(at.Pid) : prop != 0 ? Hex(prop) : null,
                            Spot = at.HasSpot ? at.K : -1, SpotId = at.HasSpot ? SpotKey(at.Pid, at.Ambient, at.K) : null,
                            HasRecord = r.C(VKey) != 0, Key = cp != null && cp.Key != 0 ? Hex(cp.Key) : null, Plate = cp != null ? cp.Plate : null,
                            PlateEdit = cp != null && cp.Why == null, PlateWhy = cp != null ? cp.Why : "layout", PlateReverts = cp != null && cp.Reverts,
                            UpgradeEdit = cu != null && cu.Why == null,
                        };
                        if (c.Property != null) c.PropertyLabel = PropertyLabel(X(c.Property));
                        if (cu != null && cu.Why == null)
                        {
                            c.Installed = cu.Installed.Select(i => UpgradeNames[i]).ToList();
                            c.CanAdd = cu.CanAdd.Select(i => UpgradeNames[i]).ToList();
                            c.Blocked = cu.Blocked.Select(i => UpgradeNames[i]).ToList();
                        }
                        s.Cars.Add(c);
                    }
                    foreach (var g in OwnedGarages(v, new uint[0]))
                        for (int k = 0; k < g.Capacity; k++)
                            s.Spots.Add(new VehiclesSpot
                            {
                                Id = SpotKey(g.Pid, g.Ambient, k), Property = Hex(g.Pid), Label = PropertyLabel(g.Pid), Garage = "garage_0" + g.Capacity,
                                Index = k, Ambient = g.Ambient, Free = !taken.Contains(SpotKey(g.Pid, g.Ambient, k)),
                            });
                    s.FreeSpots = s.Spots.Count(x => x.Free && !x.Ambient);
                    try
                    {
                        var st = new Stats(SectionText(jsav, SecStat));
                        var po = st.Value("propertiesowned", 0);
                        if (po != null) s.PropertiesOwned = (int)po.Value;
                    }
                    catch (Exception) { }
                }
                foreach (var p in props)
                {
                    Owned o = null;
                    if (v != null) v.Owned.TryGetValue(p.Id, out o);
                    s.Properties.Add(new VehiclesProperty
                    {
                        Id = Hex(p.Id), Kind = p.Kind, Label = PropertyLabel(p.Id), Owned = o != null, LayoutOk = o != null && o.ShapeOk,
                        CanGive = v != null && o == null && p.Kind == "garage",
                        Spots = p.Containers.Where(c => Garages.ContainsKey(c.Garage)).Sum(c => Garages[c.Garage]),
                    });
                }
                foreach (var m in models)
                {
                    if (!Offered(m.Hash)) continue;
                    var d = Donor(m.Hash);
                    s.Models.Add(new VehiclesModel
                    {
                        Id = Hex(m.Hash), Name = m.Name, Label = ModelLabel(m.Hash), Class = m.Class, Owned = ownedModels.Contains(m.Hash),
                        Special = IsSpecial(m.Hash), Tested = Array.IndexOf(SaveVehiclesData.SpecialTested, m.Hash) >= 0, Source = d.Source,
                    });
                }
            }
            catch (Exception e) { if (s.Problem == null) s.Problem = e.Message; }
            return s;
        }

        /// A model Add takes without Save Garage's experimental switch: a garage_seen model, or a special one, with a record.
        static bool Offered(uint mh)
        {
            ModelInfo m;
            if (!modelByHash.TryGetValue(mh, out m) || m.Tag == "edition") return false;
            if (m.Tag == "garage_unseen" && !IsSpecial(mh)) return false;
            return RecordMode(mh) == "donor";
        }

        // ================================================================ the request (garage._choice)

        static uint HexId(string x, string what)
        {
            var m = x != null ? HexRe.Match(x.Trim()) : null;
            if (m == null || !m.Success) throw new SaveException("not a " + what + " id (8 hex digits): " + x);
            return X(m.Groups[1].Value);
        }

        sealed class Target { public string Id; public bool BySpot; public uint Key; public uint Pid; public bool Ambient; public int K; }

        static Target RemoveTarget(string x)
        {
            if (x != null && x.Contains(":"))
            {
                var m = SpotRe.Match(x.Trim());
                if (!m.Success || !m.Groups[3].Success) throw new SaveException("not a spot id (\"<property>:<spot>\"): " + x);
                var t = new Target { BySpot = true, Pid = X(m.Groups[1].Value), Ambient = m.Groups[2].Success, K = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) };
                t.Id = SpotKey(t.Pid, t.Ambient, t.K);
                return t;
            }
            uint key = HexId(x, "record");
            if (key == 0) throw new SaveException("a car without a record is named by its spot");
            return new Target { Key = key, Id = Hex(key) };
        }

        sealed class AddReq
        {
            public uint Model; public byte[] Plate;
            public bool HasSpot; public uint Pid; public bool Ambient; public int K = -1;
            public string Mode; public Gar Gar; public int At;
        }

        sealed class PlateReq { public uint Key; public string From, To; public byte[] New; }
        sealed class UpReq { public uint Key; public List<int> Add = new List<int>(); }

        sealed class Req
        {
            public List<uint> Give = new List<uint>();
            public List<AddReq> Add = new List<AddReq>();
            public List<PlateReq> Plates = new List<PlateReq>();
            public List<UpReq> Ups = new List<UpReq>();
            public List<Target> Remove = new List<Target>();
            public bool Ledger;
        }

        static Req Check(VehiclesEdit e)
        {
            var q = new Req { Ledger = e.Ledger };
            foreach (var x in e.Plates ?? new List<VehiclesPlate>())
            {
                if (x == null || x.From == null) throw new SaveException("a plate change names the car's record and the plate it has");
                uint key = HexId(x.Key, "record");
                if (key == 0 || q.Plates.Any(p => p.Key == key)) throw new SaveException("each car's plate is changed once");
                var nb = PlateBytes(x.To);
                q.Plates.Add(new PlateReq { Key = key, From = x.From, New = nb, To = PlateText(nb) });
            }
            foreach (var x in e.Upgrades ?? new List<VehiclesUpgrade>())
            {
                if (x == null || x.Add == null || x.Add.Count == 0) throw new SaveException("an upgrade change names the car and the upgrades");
                uint key = HexId(x.Key, "record");
                if (key == 0 || q.Ups.Any(u => u.Key == key)) throw new SaveException("each car's upgrades are changed once");
                var u2 = new UpReq { Key = key };
                foreach (var name in x.Add)
                {
                    int i = Array.IndexOf(UpgradeNames, (name ?? "").ToLowerInvariant());
                    if (i < 0) throw new SaveException("only turbo, transmission and nitrous are supported (engine stages, brakes and the rest are not mapped yet)");
                    if (!u2.Add.Contains(i)) u2.Add.Add(i);
                }
                q.Ups.Add(u2);
            }
            foreach (var x in e.Give ?? new List<string>())
            {
                uint pid = HexId(x, "property");
                PropInfo p;
                if (!propById.TryGetValue(pid, out p)) throw new SaveException("a property the editor doesn't know: " + x);
                if (ExperimentalKinds.Contains(p.Kind)) throw new SaveException("Save Garage gives that property (" + p.Kind + ") only as an experiment; not offered here");
                if (p.Kind != "garage") throw new SaveException("edition garages come with paid editions; not offered here");
                if (!q.Give.Contains(pid)) q.Give.Add(pid);
            }
            foreach (var a in e.Add ?? new List<VehiclesAdd>())
            {
                if (a == null) throw new SaveException("an empty add");
                uint mh = HexId(a.Model, "model");
                ModelInfo m;
                if (!modelByHash.TryGetValue(mh, out m)) throw new SaveException("a model the editor doesn't know: " + a.Model);
                if (m.Tag == "edition") throw new SaveException("edition cars are not offered here");
                if (m.Tag == "garage_unseen" && !IsSpecial(mh))
                    throw new SaveException(ModelLabel(mh) + " is never in a game-written garage: the game can't build its parts (Save Garage: experimental only)");
                var r = new AddReq { Model = mh, Plate = a.Plate != null ? PlateBytes(a.Plate) : null };
                if (a.Spot != null)
                {
                    var sm = SpotRe.Match(a.Spot.Trim());
                    if (!sm.Success) throw new SaveException("not a spot id: " + a.Spot);
                    r.HasSpot = true; r.Pid = X(sm.Groups[1].Value); r.Ambient = sm.Groups[2].Success;
                    r.K = sm.Groups[3].Success ? int.Parse(sm.Groups[3].Value, CultureInfo.InvariantCulture) : -1;
                    if (r.Ambient) throw new SaveException("a safehouse's parking is for the story's cars (Save Garage: experimental only)");
                }
                q.Add.Add(r);
            }
            var ids = new HashSet<string>();
            foreach (var x in e.Remove ?? new List<string>())
            {
                var t = RemoveTarget(x);
                if (ids.Add(t.Id)) q.Remove.Add(t);
            }
            return q;
        }

        // ================================================================ planning (garage._plan, _plan_plates, _plan_upgrades)

        static readonly Dictionary<string, int[]> SpotOrder = new Dictionary<string, int[]>
        {
            { "1/0", new[] { 0 } }, { "2/0", new[] { 1, 0 } }, { "3/0", new[] { 0, 1, 2 } },
            { "1/1", new[] { 0 } }, { "2/1", new[] { 0, 1 } }, { "3/1", new[] { 0, 1, 2 } },
        };
        static int[] Order(Gar g) { return SpotOrder[g.Capacity + "/" + (g.Ambient ? 1 : 0)]; }

        static void Plan(Req q, View v, out List<uint> gives, out List<AddReq> adds)
        {
            gives = q.Give.Where(p => !v.Owned.ContainsKey(p)).ToList();
            adds = new List<AddReq>();
            var taken = Taken(v);
            var garages = OwnedGarages(v, gives);
            var prio = new Dictionary<string, int> { { "garage", 0 }, { "unavailable", 0 }, { "safehouse", 1 }, { "story", 1 }, { "edition", 2 } };
            foreach (var a in q.Add)
            {
                var m = modelByHash[a.Model];
                string mode = RecordMode(a.Model);
                if (a.Plate != null && mode != "donor") throw new SaveException("a plate goes in a record, and " + ModelLabel(a.Model) + " is added without one");
                Gar pickG = null; int pickK = -1;
                if (!a.HasSpot)
                {
                    if (v.Vehicles.Any(r => r.Item == m.Item)) continue;              // owned already: applying again changes nothing
                    foreach (var g in garages.OrderBy(g => g.Ambient ? 1 : 0).ThenBy(g => { int x; return prio.TryGetValue(g.Kind, out x) ? x : 3; }))
                    {
                        if (g.Ambient) continue;                                         // a safehouse's parking: experimental only
                        foreach (var k in Order(g)) if (!taken.Contains(SpotKey(g.Pid, g.Ambient, k))) { pickG = g; pickK = k; break; }
                        if (pickG != null) break;
                    }
                    if (pickG == null) throw new SaveException("no free garage spot: give a garage or free a spot first");
                }
                else
                {
                    PropInfo p;
                    if (!propById.TryGetValue(a.Pid, out p) || p.Kind == "impound") throw new SaveException("no such garage spot: " + Hex(a.Pid));
                    if (!v.Owned.ContainsKey(a.Pid) && !gives.Contains(a.Pid)) throw new SaveException("the save doesn't own " + PropertyLabel(a.Pid));
                    if (v.Owned.ContainsKey(a.Pid) && !v.Owned[a.Pid].ShapeOk) throw Layout();
                    var gs = garages.Where(g => g.Pid == a.Pid && g.Ambient == a.Ambient).ToList();
                    if (gs.Count == 0) throw new SaveException("no such garage spot: " + Hex(a.Pid));
                    var g0 = gs[0];
                    int k = a.K;
                    if (k < 0)
                    {
                        if (g0.Row != null && v.Vehicles.Any(r => r.ParentGuid == g0.Row.Guid && r.Item == m.Item)) continue;
                        k = -1;
                        foreach (var x in Order(g0)) if (!taken.Contains(SpotKey(a.Pid, a.Ambient, x))) { k = x; break; }
                        if (k < 0) throw new SaveException(PropertyLabel(a.Pid) + " has no free spot");
                    }
                    if (k >= g0.Capacity) throw new SaveException(PropertyLabel(a.Pid) + " has " + g0.Capacity + " spot(s)");
                    if (taken.Contains(SpotKey(a.Pid, a.Ambient, k)))
                    {
                        var here = v.Vehicles.Where(r => g0.Row != null && r.ParentGuid == g0.Row.Guid && r.Slot == Spot[k]).ToList();
                        if (here.Count > 0 && here[0].Item == m.Item) continue;          // that very car is there already
                        throw new SaveException("spot " + (k + 1) + " of " + PropertyLabel(a.Pid) + " is taken");
                    }
                    pickG = g0; pickK = k;
                }
                if (mode == "none") throw new SaveException(ModelLabel(a.Model) + " has no record to add it with: it would spawn without wheels (Save Garage: experimental only)");
                taken.Add(SpotKey(pickG.Pid, pickG.Ambient, pickK));
                a.Mode = mode; a.Gar = pickG; a.At = pickK;
                adds.Add(a);
            }
        }

        sealed class PlatePlan { public long Guid; public uint Key, Pid; public int Index, Offset, K; public byte[] Old, New; public string From, To; }
        sealed class UpPlan { public long Guid; public uint Key, Pid; public int Index, K; public ModelInfo Model; public List<int> Add = new List<int>(); public List<uint[]> Rows = new List<uint[]>(); public List<uint> Words = new List<uint>(); }

        static List<PlatePlan> PlanPlates(Req q, View v, List<JNode> recs)
        {
            var o = new List<PlatePlan>();
            if (q.Plates.Count == 0) return o;
            var cars = Plates(v, recs);
            foreach (var e in q.Plates)
            {
                var hits = cars.Where(c => c.Value.Key == e.Key && c.Value.Key != 0).ToList();
                if (hits.Count == 0) throw new SaveException("no car with record " + Hex(e.Key) + " in this save (read it again)");
                var car = hits[0].Value;
                if (hits.Count != 1 || car.Why != null) throw new SaveException("the save holds no plate it keeps for that car (" + (car.Why ?? "shared") + ")");
                if (car.Old.SequenceEqual(e.New)) continue;
                if (car.Plate != e.From) throw new SaveException("that car's plate is not " + e.From + " any more (read the save again)");
                var r = v.ByGuid[hits[0].Key];
                var cont = v.ByGuid[v.ByGuid[r.ParentGuid].ParentGuid];
                o.Add(new PlatePlan { Guid = r.Guid, Key = e.Key, Index = car.Index, Offset = car.Offset, Old = car.Old, New = e.New, From = car.Plate, To = e.To, Pid = v.ByGuid[cont.ParentGuid].Item, K = Array.IndexOf(Spot, r.Slot) });
            }
            return o;
        }

        static List<UpPlan> PlanUpgrades(Req q, View v, List<JNode> recs)
        {
            var o = new List<UpPlan>();
            if (q.Ups.Count == 0) return o;
            var ups = Upgrades(v, recs, Plates(v, recs));
            foreach (var e in q.Ups)
            {
                var hits = ups.Where(u => u.Value.Key == e.Key && u.Value.Key != 0).ToList();
                if (hits.Count == 0) throw new SaveException("no car with record " + Hex(e.Key) + " in this save (read it again)");
                var up = hits[0].Value;
                if (hits.Count != 1 || up.Why != null) throw new SaveException("that car takes no upgrades here (" + (up.Why ?? "shared") + ")");
                var pl = new UpPlan { Guid = hits[0].Key, Key = e.Key, Index = up.Index, Model = up.Model };
                foreach (var u in e.Add)
                {
                    if (up.Blocked.Contains(u)) throw new SaveException("that car's " + UpgradeSlot[u] + " slot holds another part");
                    if (up.Installed.Contains(u)) continue;
                    pl.Add.Add(u);
                    if (!up.HasItem[u]) pl.Rows.Add(new[] { UpgradeItem[u], up.SlotHash[u] });
                    if (!up.HasWord[u]) pl.Words.Add(UpgradeWord[u]);
                }
                if (pl.Add.Count == 0) continue;
                var r = v.ByGuid[pl.Guid];
                var cont = v.ByGuid[v.ByGuid[r.ParentGuid].ParentGuid];
                pl.Pid = v.ByGuid[cont.ParentGuid].Item; pl.K = Array.IndexOf(Spot, r.Slot);
                o.Add(pl);
            }
            return o;
        }

        // ================================================================ building the rows (garage._build)

        sealed class Guids
        {
            readonly ulong hi;
            readonly SortedSet<uint> taken;
            ulong next;
            public Guids(HashSet<ulong> used, uint hi)
            {
                this.hi = hi;
                taken = new SortedSet<uint>(used.Where(g => (g >> 32) == hi).Select(g => (uint)(g & M32)));
                next = (taken.Count > 0 ? (ulong)taken.Max : 0) + GuidGap;
            }
            public List<long> Block(int n)
            {
                ulong lo = next;
                bool clash = lo + (ulong)n - 1 > M32;
                for (ulong x = lo; !clash && x < lo + (ulong)n; x++) if (taken.Contains((uint)x)) clash = true;
                if (clash)
                {
                    bool found = false;
                    long a = -1;
                    foreach (var b in taken.Select(x => (long)x).Concat(new[] { (long)M32 + 1 }))
                    {
                        if (b - a - 1 >= n + 2 * GuidGap) { lo = (ulong)(a + 1 + GuidGap); found = true; break; }
                        a = b;
                    }
                    if (!found) throw new SaveException("no room for new rows under this save's GUID prefix");
                }
                var o = new List<long>();
                for (ulong x = lo; x < lo + (ulong)n; x++) { taken.Add((uint)x); o.Add(S64((hi << 32) | x)); }
                next = lo + (ulong)n;
                return o;
            }
        }

        /// A new nonzero 32-bit value no part of the save uses, derived from seed (the same edit writes the same value).
        static uint Fresh32(string seed, HashSet<uint> taken)
        {
            for (int k = 0; ; k++)
            {
                uint x = JE(seed + ":" + k);
                if (!taken.Contains(x) && x != 0 && x != M32) { taken.Add(x); return x; }
            }
        }

        sealed class NewRow
        {
            public int List; public long Guid, ParentGuid; public int P;
            public Dictionary<string, string> Tok = new Dictionary<string, string>();
        }

        static NewRow MainRow(long guid, long parent, uint item, uint slot, bool eq)
        {
            var r = new NewRow { List = 1, Guid = guid, ParentGuid = parent };
            r.Tok[G] = guid.ToString(CultureInfo.InvariantCulture); r.Tok[I] = item.ToString(CultureInfo.InvariantCulture);
            r.Tok[S] = slot.ToString(CultureInfo.InvariantCulture); r.Tok[Q] = "1"; r.Tok[F] = eq ? "true" : "false";
            return r;
        }

        static NewRow VehicleRow(long guid, long parent, uint item, uint slot, uint park, uint serial, uint key, int bits, uint prop, uint preset)
        {
            var r = MainRow(guid, parent, item, slot, false);
            r.List = 2;
            Action<string, long> put = (k, x) => r.Tok[k] = x.ToString(CultureInfo.InvariantCulture);
            put(VImpound, 0); put(VPark, S32(park)); put(VSerial, S32(serial)); put(VB3, 0); put(VA5, 0); put(VKey, S32(key)); put(VBits, bits);
            put(VOwner, 0); put(VProp, S32(prop)); put(VRepair, 0); put(VPreset, S32(preset)); r.Tok[VX95] = "true"; put(VRadio, 0);
            return r;
        }

        /// The rows a newly added car carries under it: registration, the base wear rows and its trunk (garage._vehicle_child_rows).
        static List<object[]> ChildRows(ModelInfo m)
        {
            var o = new List<object[]>();
            if (!NoRegClasses.Contains(m.Class) && m.GameClass != "VC_CYCLE")
            {
                o.Add(new object[] { RegistrationItem, SRegistration, true });
                if (WearClasses.Contains(m.Class) && m.Name.Length > 0)
                    for (int i = 0; i < WearKinds.Length; i++) o.Add(new object[] { WearItems[i], H("slotid_vmod_" + m.Name + "_base_wear_" + WearKinds[i]), false });
            }
            if (m.Trunk != 0) o.Add(new object[] { H("vehicle_trunk_storage_" + m.Trunk), STrunk, false });
            return o;
        }

        sealed class NewRecord { public uint Key; public RecSrc Src; public byte[] Plate; }
        sealed class Built { public List<NewRow> Rows = new List<NewRow>(); public List<NewRecord> Records = new List<NewRecord>(); public Dictionary<AddReq, uint> Keys = new Dictionary<AddReq, uint>(); }

        static Built Build(View v, Ctx ctx, List<uint> gives, List<AddReq> adds, List<UpPlan> ups)
        {
            var b = new Built();
            var guids = new Guids(ctx.Guids, v.OwnHi);
            var serialTaken = new HashSet<uint>(ctx.Serials.Concat(ctx.Tracked).Concat(SaveVehiclesData.EditionSerials));
            var keyTaken = new HashSet<uint>(ctx.Records.Concat(ctx.Keys).Concat(ctx.Tracked));
            var garageGuid = new Dictionary<string, long>();
            foreach (var pid in gives)
            {
                var p = propById[pid];
                int size = 1 + p.Containers.Select(c => c.Off).Concat(p.Containers.Where(c => c.Garage != 0).Select(c => c.GOff)).Concat(new[] { 0 }).Max();
                var block = guids.Block(size);
                var parent = p.Storage == PropertyStorage ? v.Storage : v.Impound;
                b.Rows.Add(MainRow(block[0], parent.Guid, pid, SProperty, false));
                foreach (var c in p.Containers)
                {
                    b.Rows.Add(MainRow(block[c.Off], block[0], c.Item, c.Slot, false));
                    if (c.Garage != 0)
                    {
                        b.Rows.Add(MainRow(block[c.GOff], block[c.Off], c.Garage, SGarage, false));
                        garageGuid[Hex(pid) + "/" + (c.Slot == SAmbient ? 1 : 0)] = block[c.GOff];
                    }
                }
            }
            foreach (var a in adds)
            {
                var m = modelByHash[a.Model];
                var kids = ChildRows(m);
                var block = guids.Block(1 + kids.Count);
                long gguid = a.Gar.Row != null ? a.Gar.Row.Guid : garageGuid[Hex(a.Gar.Pid) + "/" + (a.Gar.Ambient ? 1 : 0)];
                var src = Donor(a.Model);
                uint low = (uint)((ulong)block[0] & M32);
                uint serial;
                if (src.Config != 0 && !serialTaken.Contains(src.Config) && src.Config != M32) { serialTaken.Add(src.Config); serial = src.Config; }
                else serial = Fresh32("sgarage/serial/" + Hex(a.Model) + "/" + low, serialTaken);
                uint key = Fresh32("sgarage/record/" + Hex(a.Model) + "/" + low, keyTaken);
                b.Records.Add(new NewRecord { Key = key, Src = src, Plate = a.Plate });
                b.Keys[a] = key;
                b.Rows.Add(VehicleRow(block[0], gguid, m.Item, Spot[a.At], Spot[a.At], serial, key, ParkedBitsWithRecord, a.Gar.Pid, src.Preset));
                for (int i = 0; i < kids.Count; i++) b.Rows.Add(MainRow(block[i + 1], block[0], (uint)kids[i][0], (uint)kids[i][1], (bool)kids[i][2]));
            }
            foreach (var u in ups)
            {
                if (u.Rows.Count == 0) continue;
                var block = guids.Block(u.Rows.Count);
                for (int i = 0; i < u.Rows.Count; i++) b.Rows.Add(MainRow(block[i], u.Guid, u.Rows[i][0], u.Rows[i][1], false));
            }
            return b;
        }

        // ================================================================ writing the inventory, and checking it

        /// Every column of Lucia's lists as token lists, with Items and ParentGuids, to compare a result with what was planned.
        sealed class Snap { public List<List<KeyValuePair<string, List<string>>>> Lists = new List<List<KeyValuePair<string, List<string>>>>(); public List<string> Items, Parents; public List<string> Keys; public Dictionary<string, string> Other = new Dictionary<string, string>(); }

        static Snap Snapshot(string t, JNode inv)
        {
            var s = new Snap { Keys = KeysInOrder(inv) };
            foreach (var key in Lists)
            {
                var obj = inv[key];
                s.Lists.Add(KeysInOrder(obj).Select(k => new KeyValuePair<string, List<string>>(k, Vals(obj[k]).Select(x => Tok(t, x)).ToList())).ToList());
            }
            s.Items = Vals(inv[KItems]).Select(x => Tok(t, x)).ToList();
            s.Parents = Vals(inv[KParents]).Select(x => Tok(t, x)).ToList();
            foreach (var k in s.Keys) if (!Lists.Contains(k) && k != KItems && k != KParents) s.Other[k] = Tok(t, inv[k]);
            return s;
        }

        static bool Same(Snap a, Snap b)
        {
            if (!a.Keys.SequenceEqual(b.Keys) || !a.Items.SequenceEqual(b.Items) || !a.Parents.SequenceEqual(b.Parents)) return false;
            if (a.Other.Count != b.Other.Count || a.Other.Any(kv => !b.Other.ContainsKey(kv.Key) || b.Other[kv.Key] != kv.Value)) return false;
            for (int i = 0; i < a.Lists.Count; i++)
            {
                if (a.Lists[i].Count != b.Lists[i].Count) return false;
                for (int k = 0; k < a.Lists[i].Count; k++)
                    if (a.Lists[i][k].Key != b.Lists[i][k].Key || !a.Lists[i][k].Value.SequenceEqual(b.Lists[i][k].Value)) return false;
            }
            return true;
        }

        /// The new section must be the old one outside Lucia's inventory, and her inventory exactly `want`.
        static void VerifyInventory(View v, string t2, Snap want)
        {
            var v2 = MakeView(t2);                                     // every rule the game keeps still holds
            int a = v.Inv.Start, z = v.Inv.End;
            if (t2.Substring(0, a) != v.Text.Substring(0, a) || !t2.EndsWith(v.Text.Substring(z), StringComparison.Ordinal) || v2.Inv.Start != a) throw Failed();
            if (!Same(Snapshot(t2, v2.Inv), want)) throw Failed();
            for (int i = 1; i < v.InvList.Arr.Count; i++)
                if (Tok(t2, v2.InvList.Arr[i]) != Tok(v.Text, v.InvList.Arr[i])) throw Failed();
        }

        /// Append the rows to Lucia's main and vehicle lists, their Items entries and the new ParentGuids (garage._write_inventory).
        static string WriteInventory(View v, List<NewRow> rows)
        {
            var parents = new List<long>(v.Parents);
            var index = new Dictionary<long, int>();
            for (int i = 0; i < parents.Count; i++) index[parents[i]] = i;
            var newParents = new List<long>();
            var items = new List<long>();
            int nMain = v.Rows.Count(r => r.List == 1), nVeh = v.Rows.Count(r => r.List == 2);
            var main = new List<NewRow>(); var veh = new List<NewRow>();
            foreach (var r in rows)
            {
                int ix;
                if (!index.TryGetValue(r.ParentGuid, out ix)) { index[r.ParentGuid] = ix = parents.Count; parents.Add(r.ParentGuid); newParents.Add(r.ParentGuid); }
                r.P = ix;
                r.Tok[P] = ix.ToString(CultureInfo.InvariantCulture);
                if (r.List == 1) { items.Add(((long)(nMain + main.Count) << 4) | 1); main.Add(r); }
                else { items.Add(((long)(nVeh + veh.Count) << 4) | 2); veh.Add(r); }
            }
            var t = v.Text;
            var eds = new List<Splice>();
            if (newParents.Count > 0) eds.Add(Append(v.Inv[KParents], newParents.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToList()));
            eds.Add(Append(v.Inv[KItems], items.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToList()));
            if (veh.Count > 0) foreach (var k in VehCols) eds.Add(Append(v.Inv[KVeh][k], veh.Select(r => r.Tok[k]).ToList()));
            if (main.Count > 0) foreach (var k in MainCols) eds.Add(Append(v.Inv[KMain][k], main.Select(r => r.Tok[k]).ToList()));
            var t2 = ApplySplices(t, eds);
            // what it must be: the old values with exactly these appended
            var want = Snapshot(t, v.Inv);
            for (int c = 0; c < want.Lists[0].Count; c++) want.Lists[0][c].Value.AddRange(main.Select(r => r.Tok[want.Lists[0][c].Key]));
            for (int c = 0; c < want.Lists[1].Count; c++) want.Lists[1][c].Value.AddRange(veh.Select(r => r.Tok[want.Lists[1][c].Key]));
            want.Items.AddRange(items.Select(x => x.ToString(CultureInfo.InvariantCulture)));
            want.Parents.AddRange(newParents.Select(x => x.ToString(CultureInfo.InvariantCulture)));
            VerifyInventory(v, t2, want);
            return t2;
        }

        // ================================================================ records (the Vehicles section)

        static string RecordToken(uint key, byte[] raw, uint crc)
        {
            return "{\"" + KRecId + "\":" + key.ToString(CultureInfo.InvariantCulture) + ",\"" + KRecVer + "\":1,\"" + KRecCrc + "\":" + crc.ToString(CultureInfo.InvariantCulture)
                + ",\"" + KRecBytes + "\":{\"$content\":\"char_array\",\"$data\":[" + string.Join(",", raw.Select(x => x.ToString(CultureInfo.InvariantCulture))) + "]}}";
        }

        /// A record's bytes, built from a stock build (garage._stock_record_raw) or a donor with the plate written (_donor_raw).
        static byte[] RecordBytes(RecSrc d, byte[] plate, uint footer)
        {
            plate = plate ?? PlateBytes(DonorPlate);
            if (plate.Length != PlateLen) throw Failed();
            bool gf;
            if (d.Kind == "stock")
            {
                var parts = d.Bytes;
                if (parts.Length == 0 || parts.Length % 4 != 0 || parts.Length / 4 > 0xffff) throw Failed();
                int wc = parts.Length / 4, total = 42 + parts.Length + 12 + PlateLen + 12;
                var o = new byte[total];
                Action<int, uint> w = (at, x) => BitConverter.GetBytes(x).CopyTo(o, at);
                w(0, (uint)total); w(4, 0); w(8, 10); w(12, 1); w(16, d.Spec); w(20, d.Header);
                o[24] = 0; o[25] = 0;
                w(26, 1); w(30, (uint)(4 * wc + 4)); w(34, 0); w(38, (uint)wc);
                Array.Copy(parts, 0, o, 42, parts.Length);
                int pAt = 42 + parts.Length;
                w(pAt, PlateTag); w(pAt + 4, PlateLen); w(pAt + 8, 0);
                Array.Copy(plate, 0, o, pAt + 12, PlateLen);
                w(pAt + 12 + PlateLen, M32); w(pAt + 16 + PlateLen, footer); w(pAt + 20 + PlateLen, 0);
                int off = RecordPlate(o, out gf);
                var words = RecordWords(o);
                if (off < 0 || !gf || !Sub(o, off, PlateLen).SequenceEqual(plate) || words == null || words.Length != wc) throw Failed();
                return o;
            }
            var raw = (byte[])d.Bytes.Clone();
            if (Crc32(raw) != d.Crc || U32(raw, 0) != raw.Length) throw Failed();
            int p = RecordPlate(raw, out gf);
            if (p < 0 || !gf) throw Failed();
            Array.Copy(plate, 0, raw, p, PlateLen);
            return raw;
        }

        /// The terminator footer of the save's last valid record, or 2 (garage._record_footer).
        static uint Footer(List<JNode> recs)
        {
            for (int i = recs.Count - 1; i >= 0; i--)
            {
                var raw = RecordRaw(recs[i]);
                if (raw != null && RecordTlvs(raw) != null) return U32(raw, raw.Length - 8);
            }
            return DefaultFooter;
        }

        sealed class RecEdit { public int Index; public byte[] Raw; public uint Crc; }

        /// The Vehicles section with plate and upgrade edits made in place and the new records appended; checked after.
        static string WriteRecords(string t, List<PlatePlan> plates, List<UpPlan> ups, List<NewRecord> added, List<string> log)
        {
            var root = Parse(t);
            var arr = RecordList(root);
            var recs = arr.Arr;
            uint footer = Footer(recs);
            var eds = new List<Splice>();
            var edited = new Dictionary<int, RecEdit>();
            foreach (var idx in plates.Select(p => p.Index).Concat(ups.Where(u => u.Words.Count > 0).Select(u => u.Index)).Distinct().ToList())
            {
                var old = recs[idx];
                var raw = RecordRaw(old);
                if (raw == null) throw Failed();
                var p = plates.FirstOrDefault(x => x.Index == idx);
                if (p != null)
                {
                    if (!Sub(raw, p.Offset, PlateLen).SequenceEqual(p.Old)) throw Failed();
                    Array.Copy(p.New, 0, raw, p.Offset, PlateLen);
                }
                var u = ups.FirstOrDefault(x => x.Index == idx && x.Words.Count > 0);
                if (u != null) raw = RecordAddWords(raw, u.Words);
                uint crc = Crc32(raw);
                var data = old[KRecBytes]["$data"];
                eds.Add(new Splice { Start = data.Start + 1, End = data.End - 1, Value = string.Join(",", raw.Select(x => x.ToString(CultureInfo.InvariantCulture))) });
                var cn = old[KRecCrc];
                bool signed = cn.Num.StartsWith("-");
                eds.Add(new Splice { Start = cn.Start, End = cn.End, Value = signed ? S32(crc).ToString(CultureInfo.InvariantCulture) : crc.ToString(CultureInfo.InvariantCulture) });
                edited[idx] = new RecEdit { Index = idx, Raw = raw, Crc = crc };
            }
            var want = new List<byte[]>();
            if (added.Count > 0)
            {
                var toks = new List<string>();
                foreach (var a in added)
                {
                    var raw = RecordBytes(a.Src, a.Plate, footer);
                    want.Add(raw);
                    toks.Add(RecordToken(a.Key, raw, Crc32(raw)));
                }
                eds.Add(new Splice { Start = arr.End - 1, End = arr.End - 1, Value = (recs.Count > 0 ? "," : "") + string.Join(",", toks) });
            }
            if (eds.Count == 0) return t;
            var t2 = ApplySplices(t, eds);
            // check: the text around the list as it was, each old record as it was or as edited, the new ones as built
            var arr2 = RecordList(Parse(t2));
            if (t2.Substring(0, arr.Start) != t.Substring(0, arr.Start) || !t2.EndsWith(t.Substring(arr.End), StringComparison.Ordinal)) throw Failed();
            if (arr2.Arr.Count != recs.Count + added.Count) throw Failed();
            for (int i = 0; i < recs.Count; i++)
            {
                RecEdit e;
                if (!edited.TryGetValue(i, out e)) { if (Tok(t2, arr2.Arr[i]) != Tok(t, recs[i])) throw Failed(); continue; }
                var raw2 = RecordRaw(arr2.Arr[i]);
                if (raw2 == null || !raw2.SequenceEqual(e.Raw) || Tok(t2, arr2.Arr[i][KRecId]) != Tok(t, recs[i][KRecId])) throw Failed();
            }
            for (int i = 0; i < added.Count; i++)
            {
                var n = arr2.Arr[recs.Count + i];
                var raw2 = RecordRaw(n);
                if (raw2 == null || !raw2.SequenceEqual(want[i]) || Low32(n[KRecId].Num) != added[i].Key) throw Failed();
            }
            foreach (var p in plates)
            {
                bool gf; var raw2 = RecordRaw(arr2.Arr[p.Index]); int off = raw2 != null ? RecordPlate(raw2, out gf) : -1;
                if (off < 0 || !Sub(raw2, off, PlateLen).SequenceEqual(p.New)) throw Failed();
            }
            foreach (var u in ups)
            {
                if (u.Words.Count == 0) continue;
                var raw2 = RecordRaw(arr2.Arr[u.Index]); var w = raw2 != null ? RecordWords(raw2) : null;
                if (w == null || u.Words.Any(x => !w.Contains(x))) throw Failed();
            }
            return t2;
        }

        // ================================================================ stats (featurelib.Stats, savedit._apply_stats)

        static readonly string[][] GroupTypes =
        {
            new[] { "$0x085ee24c", "int32" }, new[] { "$0x0d49085d", "float" }, new[] { "$0x77096582", "bool" }, new[] { "$0x21b27639", "bool" },
            new[] { "$0x456ae73c", "u8" }, new[] { "$0xa17a2c2b", "int16" }, new[] { "$0x40ee3695", "u32" }, new[] { "$0x97232209", "int64" }, new[] { "$0x35e4daa8", "int64" },
        };
        static readonly uint Story = H("story000");

        sealed class Cell { public string Type, Group; public int Row, Owner; public JNode Val; }

        sealed class Stats
        {
            public readonly string Text;
            readonly Dictionary<string, Cell> where = new Dictionary<string, Cell>();
            readonly Dictionary<Cell, double> changes = new Dictionary<Cell, double>();

            public Stats(string t)
            {
                Text = t;
                var st = SaveMoney.Path(Parse(t), SaveMore.Code, K(SecStat));
                if (st == null || st.Obj == null) throw new SaveException("the stats are not where the editor expects them");
                Func<string, List<uint>> table = k => st[k] != null ? st[k].Items().Select(x => Low32(x.Num ?? "0")).ToList() : new List<uint>();
                List<uint> A = table("$0x50983a95"), Qt = table("$0x592f1d24"), O = table("$0xe93457ea");
                foreach (var gt in GroupTypes)
                {
                    var g = st[gt[0]];
                    if (g == null || g.Obj == null) continue;
                    List<JNode> b = Vals(g["$0x92f37a48"]), q = Vals(g["$0x4d20ff5b"]), o = Vals(g["$0x46be9d78"]), val = Vals(g["$0x450ce2f0"]);
                    if (b.Count != val.Count || q.Count != val.Count || o.Count != val.Count) throw new SaveException("the stats are not laid out as the editor expects");
                    for (int r = 0; r < val.Count; r++)
                    {
                        int bi = (int)L(b[r]), qi = (int)L(q[r]), oi = (int)L(o[r]);
                        if (bi < 0 || bi >= A.Count || qi < 0 || qi >= Qt.Count || oi < 0 || oi >= O.Count) throw new SaveException("the stats are not laid out as the editor expects");
                        where[Key(A[bi], Qt[qi], O[oi])] = new Cell { Type = gt[1], Group = gt[0], Row = r, Owner = oi, Val = val[r] };
                    }
                }
            }

            static string Key(uint b, uint q, uint o) { return b.ToString("x8") + "/" + q.ToString("x8") + "/" + o.ToString("x8"); }

            public Cell Find(uint b, uint q) { Cell c; return where.TryGetValue(Key(b, q, Story), out c) ? c : null; }
            public Cell Find(string b, uint q) { return Find(H(b), q); }

            public static double Orig(Cell c)
            {
                var n = c.Val;
                if (c.Type == "bool") { if (n.Num == "true") return 1; if (n.Num == "false") return 0; throw new SaveException("a stat is not a value"); }
                if (n.Num == null || (c.Type != "float" && !IsInt(n))) throw new SaveException("a stat is not a value");
                return double.Parse(n.Num, CultureInfo.InvariantCulture);
            }

            public double? Value(string b, uint q) { return Value(Find(b, q)); }
            public double? Value(Cell c)
            {
                if (c == null) return null;
                double v;
                return changes.TryGetValue(c, out v) ? v : Orig(c);
            }

            public bool Set(Cell c, double v)
            {
                if (c == null) return false;
                if (c.Type == "float") v = (float)v;
                if (SameValue(c.Type, Orig(c), v)) changes.Remove(c); else changes[c] = v;
                return true;
            }

            public bool Changed { get { return changes.Count > 0; } }

            public List<SaveMore.Ed> Edits(out List<KeyValuePair<Cell, double>> planned)
            {
                planned = new List<KeyValuePair<Cell, double>>();
                var eds = new List<SaveMore.Ed>();
                foreach (var kv in changes)
                {
                    var c = kv.Key;
                    if (c.Type != "bool" && (c.Owner == 1 || c.Owner == 2)) throw new SaveException("a character's stat would change; nothing written");
                    Coerce(c.Type, kv.Value);
                    eds.Add(SaveMore.Set(c.Val, Fmt(c.Type, kv.Value)));
                    planned.Add(kv);
                }
                return eds;
            }
        }

        static bool SameValue(string type, double a, double b)
        {
            if (type == "bool") return (a != 0) == (b != 0);
            if (type == "float") return Math.Abs(a - b) <= Math.Max(1e-6, Math.Abs(b) * 1e-6);
            return (long)a == (long)b;
        }

        static void Coerce(string type, double v)
        {
            if (type == "bool") { if (v != 0 && v != 1) throw new SaveException("a value out of range"); return; }
            double hi;
            switch (type)
            {
                case "int32": hi = int.MaxValue; break;
                case "u32": hi = uint.MaxValue; break;
                case "int64": hi = long.MaxValue; break;
                case "int16": hi = short.MaxValue; break;
                case "u8": hi = 127; break;
                default: hi = 1e12; break;
            }
            if (double.IsNaN(v) || v < 0 || v > hi || (type != "float" && v != Math.Floor(v))) throw new SaveException("a value out of range");
        }

        static string Fmt(string type, double v)
        {
            if (type == "bool") return v != 0 ? "true" : "false";
            if (type == "float") return F6(v);
            return ((long)v).ToString(CultureInfo.InvariantCulture);
        }

        /// A float as the stats hold it: float32, printed "%.6f" with exact rounding (half to even).
        static string F6(double d)
        {
            double v = (float)d;
            bool neg = v < 0;
            if (neg) v = -v;
            long bits = BitConverter.DoubleToInt64Bits(v);
            int ex = (int)((bits >> 52) & 0x7ff);
            long man = bits & 0xfffffffffffffL;
            if (ex == 0 && man == 0) return (neg ? "-" : "") + "0.000000";
            if (ex == 0) ex = 1; else man |= 1L << 52;
            int e2 = ex - 1075;
            while ((man & 1) == 0) { man >>= 1; e2++; }
            long n = man * 1000000L, q;
            if (e2 >= 0) q = n << e2;
            else
            {
                int k = -e2;
                if (k > 62) q = 0;
                else
                {
                    q = n >> k;
                    long r = n - (q << k), half = 1L << (k - 1);
                    if (r > half || (r == half && (q & 1) == 1)) q++;
                }
            }
            return (neg ? "-" : "") + (q / 1000000).ToString(CultureInfo.InvariantCulture) + "." + (q % 1000000).ToString("D6", CultureInfo.InvariantCulture);
        }

        /// Write the queued stat changes in place, then read them back.
        static byte[] WriteStats(byte[] jsav, Stats st)
        {
            if (!st.Changed) return jsav;
            if (SectionText(jsav, SecStat) != st.Text) throw Failed();
            List<KeyValuePair<Cell, double>> planned = null;
            var o = SaveMore.Edit(jsav, SecStat, (t, root) =>
            {
                var eds = st.Edits(out planned);
                foreach (var kv in planned)
                    if (!SameValue(kv.Key.Type, Stats.Orig(kv.Key), Stats.Orig(new Cell { Type = kv.Key.Type, Val = FindVal(root, kv.Key) })))
                        throw new SaveException("a stat is not what was read; nothing written");
                return eds;
            });
            var back = new Stats(SectionText(o, SecStat));
            var bt = Parse(back.Text);
            foreach (var kv in planned)
            {
                var g = SaveMoney.Path(bt, SaveMore.Code, K(SecStat), kv.Key.Group);
                var vals = Vals(g != null ? g["$0x450ce2f0"] : null);
                if (kv.Key.Row >= vals.Count || !SameValue(kv.Key.Type, Stats.Orig(new Cell { Type = kv.Key.Type, Val = vals[kv.Key.Row] }), kv.Value)) throw Failed();
            }
            return o;
        }

        static JNode FindVal(JNode root, Cell c)
        {
            var g = SaveMoney.Path(root, SaveMore.Code, K(SecStat), c.Group);
            var vals = Vals(g != null ? g["$0x450ce2f0"] : null);
            if (c.Row >= vals.Count || vals[c.Row].Start != c.Val.Start) throw Failed();
            return vals[c.Row];
        }

        static float F32(double x) { return (float)x; }

        /// float32(min(count, total) / total) * 100 in float32 (featurelib.pct32).
        static double Pct32(double count, double total)
        {
            if (total == 0) return 0;
            float a = F32(Math.Min(count, total) / total);
            return F32((double)a * 100.0);
        }

        /// Queue the overall 100% figure worked out again from the cached line percentages (checklist.refresh_overall).
        static void RefreshOverall(Stats st)
        {
            var tp = st.Find("totalprogressmade", 0);
            if (tp == null) return;
            float acc = 0;
            for (int i = 0; i < SaveVehiclesData.ChecklistQual.Length; i++)
            {
                var c = st.Find(H("totalprogressmade"), SaveVehiclesData.ChecklistQual[i]);
                double p = c != null ? st.Value(c).Value : 0.0;
                acc = F32((double)acc + (double)F32((double)F32(SaveVehiclesData.ChecklistWeight[i] / 100.0) * (double)F32(p)));
            }
            st.Set(tp, acc);
        }

        // ================================================================ the compendium (vehicles_compendium.apply, count all)

        static uint CompKey(string model) { string g; return H(gameNames.TryGetValue(model, out g) ? g : model); }

        sealed class Moved { public uint Base, Item, Scope; public long Old, New; }

        /// The added models the compendium lacks listed (flag 1), with their counters, the vehicles figure, the overall
        /// 100% figure and the challenge trackers that follow the counters.
        static byte[] Compendium(byte[] jsav, List<string> names, List<string> log)
        {
            string kList = K(JE("DiscoverableMemoryData")), kType = K(JE("DiscoverableType")), kNames = K(JE("NameHashes")), kFlags = K(JE("Flags"));
            var t = SectionText(jsav, SecComp);
            var root = Parse(t);
            var list = SaveMoney.Path(root, SaveMore.Code, K(SecComp), kList);
            if (list == null || list.Arr == null) throw new SaveException("the compendium is not where the editor expects it");
            JNode entry = null;
            var listed = new HashSet<uint>();
            foreach (var e in list.Arr)
            {
                if (e.Obj == null || !IsInt(e[kType]) || e[kNames] == null || e[kFlags] == null) throw new SaveException("the compendium is not laid out as the editor expects");
                var nm = Vals(e[kNames]); var fl = Vals(e[kFlags]);
                if (nm.Count != fl.Count) throw new SaveException("the compendium is not laid out as the editor expects");
                if (e[kType].Num == "3")
                {
                    if (entry == null) entry = e;
                    foreach (var x in nm) listed.Add(Low32(x.Num));
                }
            }
            if (entry == null || entry[kNames].Obj == null || entry[kFlags].Obj == null || !(entry[kNames].Start < entry[kFlags].Start))
                throw new SaveException("the compendium is not laid out as the editor expects");
            var add = pageOrder.Where(m => names.Contains(m) && !listed.Contains(CompKey(m))).ToList();
            if (add.Count != names.Count) throw Failed();
            if (add.Count == 0) return jsav;
            var keys = add.Select(CompKey).ToList();
            var st = new Stats(SectionText(jsav, SecStat));
            uint studied = H("studied");
            var baseCell = st.Find(studied, 0x2b12592f);
            if (baseCell == null) throw new SaveException("the vehicle counters are not where the editor expects them");
            double baseOld = st.Value(baseCell).Value;
            var per = new List<KeyValuePair<uint, int>>();
            foreach (var m in add)
            {
                uint q = pages[m].Page;
                int i = per.FindIndex(x => x.Key == q);
                if (i < 0) per.Add(new KeyValuePair<uint, int>(q, 1)); else per[i] = new KeyValuePair<uint, int>(q, per[i].Value + 1);
            }
            var counted = new List<KeyValuePair<uint, int>>();
            foreach (var kv in per)
            {
                var c = st.Find(studied, kv.Key);
                if (c == null) throw new SaveException("a compendium page counter is missing");
                double old = st.Value(c).Value;
                int cap = pages[add.First(m => pages[m].Page == kv.Key)].Cap;
                counted.Add(new KeyValuePair<uint, int>(kv.Key, (int)Math.Max(0, Math.Min(kv.Value, cap - old))));
            }
            int total = counted.Sum(x => x.Value);
            var moved = new List<Moved>();
            Action<uint, int> bump = (q, k) =>
            {
                var c = st.Find(studied, q);
                if (c == null) throw new SaveException("a vehicle counter is missing");
                double old = st.Value(c).Value;
                if (k != 0)
                {
                    st.Set(c, old + k);
                    if (!moved.Any(x => x.Item == q)) moved.Add(new Moved { Base = studied, Item = q, Scope = Story, Old = (long)old, New = (long)old + k });
                    else { var mv = moved.First(x => x.Item == q); mv.New = (long)old + k; }
                }
            };
            bump(H("vehicles"), total);
            bump(0x2b12592f, total);
            foreach (var kv in counted) bump(kv.Key, kv.Value);
            st.Set(st.Find("totalprogressmade", H("vehiclesdiscovered")), Pct32(baseOld + total, 200));
            RefreshOverall(st);
            // the list: Flags come later in the text, both appended in one pass
            var eds = new List<Splice>
            {
                Append(entry[kFlags], keys.Select(x => "1").ToList()),
                Append(entry[kNames], keys.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToList()),
            };
            var t2 = ApplySplices(t, eds);
            var root2 = Parse(t2);
            var list2 = SaveMoney.Path(root2, SaveMore.Code, K(SecComp), kList);
            var e2 = list2.Arr.First(e => e[kType].Num == "3");
            if (!Vals(e2[kNames]).Select(x => x.Num).SequenceEqual(Vals(entry[kNames]).Select(x => x.Num).Concat(keys.Select(x => x.ToString(CultureInfo.InvariantCulture))))
                || !Vals(e2[kFlags]).Select(x => x.Num).SequenceEqual(Vals(entry[kFlags]).Select(x => x.Num).Concat(keys.Select(x => "1"))))
                throw Failed();
            var o = Put(jsav, SecComp, t2);
            o = MirrorTrackers(o, moved, log);
            o = WriteStats(o, st);
            log.Add("compendium: " + add.Count + " vehicle model(s) listed as discovered, " + total + " counted (base models " + baseOld + " -> " + (baseOld + total) + ")");
            return o;
        }

        static uint StrictHex(JNode n)
        {
            var d = n != null ? n["$data"] : null;
            uint v;
            if (d == null || d.Str == null || !d.Str.StartsWith("0x") || !uint.TryParse(d.Str.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
                throw new SaveException("the challenges are not laid out as the editor expects");
            return v;
        }

        static void Scores(JNode p, List<KeyValuePair<JNode, uint[]>> o)
        {
            if (p == null || p.Obj == null) return;
            var sub = p[K(JE("saveParams"))];
            if (sub != null)
            {
                if (sub.Arr == null) throw new SaveException("the challenges are not laid out as the editor expects");
                foreach (var x in sub.Arr) Scores(x, o);
            }
            var score = p[K(JE("score"))]; var src = p[K(JE("sourceId"))];
            if (score != null && src != null && src.Obj != null && src[K(JE("BaseId"))] != null)
                o.Add(new KeyValuePair<JNode, uint[]>(score, new[] { StrictHex(src[K(JE("BaseId"))]), StrictHex(src[K(JE("ItemId"))]), StrictHex(src[K(JE("Scope"))]) }));
        }

        /// Incomplete challenge trackers whose score follows a moved counter and equals its old value get the new one.
        static byte[] MirrorTrackers(byte[] jsav, List<Moved> moved, List<string> log)
        {
            if (moved.Count == 0) return jsav;
            Parse(SectionText(jsav, SecChal));                          // a section that doesn't parse is refused, nothing written
            int n = 0;
            var o = SaveMore.Edit(jsav, SecChal, (t, root) =>
            {
                var sets = SaveMoney.Path(root, SaveMore.Code, K(SecChal), K(JE("savedChallengeSets")));
                if (sets == null || sets.Arr == null) throw new SaveException("the challenges are not where the editor expects them");
                var eds = new List<SaveMore.Ed>();
                foreach (var set in sets.Arr)
                {
                    if (set.Obj == null) throw new SaveException("the challenges are not laid out as the editor expects");
                    StrictHex(set[K(JE("challengeSetId"))]);
                    var lst = set[K(JE("savedChallenges"))];
                    if (lst == null || lst.Arr == null) throw new SaveException("the challenges are not laid out as the editor expects");
                    foreach (var r in lst.Arr)
                    {
                        var done = r[K(JE("isComplete"))];
                        if (r.Obj == null || done == null || (done.Num != "true" && done.Num != "false") || r[K(JE("pSaveParam"))] == null)
                            throw new SaveException("the challenges are not laid out as the editor expects");
                        StrictHex(r[K(JE("challengeId"))]);
                        if (done.Num == "true") continue;
                        var sc = new List<KeyValuePair<JNode, uint[]>>();
                        Scores(r[K(JE("pSaveParam"))], sc);
                        foreach (var x in sc)
                        {
                            var m = moved.FirstOrDefault(y => y.Base == x.Value[0] && y.Item == x.Value[1] && y.Scope == x.Value[2]);
                            if (m == null) continue;
                            var tok = Tok(t, x.Key);
                            var bare = tok.TrimStart('-');
                            if (bare.Length == 0 || !bare.All(char.IsDigit)) continue;
                            if (tok != m.Old.ToString(CultureInfo.InvariantCulture)) continue;
                            eds.Add(SaveMore.Set(x.Key, m.New.ToString(CultureInfo.InvariantCulture)));
                            n++;
                        }
                    }
                }
                return eds;
            });
            if (n > 0) log.Add(n + " challenge tracker score(s) kept in step");
            return o;
        }

        // ================================================================ unlock lists and the ledger

        static byte[] WriteUnlock(byte[] jsav, int section, List<long[]> edits)
        {
            string kStates = K(JE("UnlockItemPackedDataArray"));
            var j = SaveMoney.Load(jsav);
            var t = SaveMoney.Text(j, section);
            var pl = SaveMoney.Path(Parse(t), SaveMore.Code, K(j.Ents[section][0]));
            var vals = Vals(pl != null ? pl[kStates] : null);
            var eds = new List<Splice>();
            foreach (var e in edits)
            {
                int pos = (int)e[0];
                if (pos >= vals.Count || Tok(t, vals[pos]) != e[1].ToString(CultureInfo.InvariantCulture)) throw Failed();
                eds.Add(new Splice { Start = vals[pos].Start, End = vals[pos].End, Value = e[2].ToString(CultureInfo.InvariantCulture) });
            }
            var t2 = ApplySplices(t, eds);
            var pl2 = SaveMoney.Path(Parse(t2), SaveMore.Code, K(j.Ents[section][0]));
            var v2 = Vals(pl2 != null ? pl2[kStates] : null);
            if (v2.Count != vals.Count) throw Failed();
            for (int i = 0; i < vals.Count; i++)
            {
                var e = edits.FirstOrDefault(x => x[0] == i);
                if (Tok(t2, v2[i]) != (e != null ? e[2].ToString(CultureInfo.InvariantCulture) : Tok(t, vals[i]))) throw Failed();
            }
            return SaveMoney.Replace(j, section, t2);
        }

        static string LedgerEntry(long id, long balance)
        {
            return "{\"$0x9d8e7980\":" + id.ToString(CultureInfo.InvariantCulture) + ",\"$0x6d0bd92f\":" + Lucia.ToString(CultureInfo.InvariantCulture)
                + ",\"$0xf0e40798\":{\"$data\":\"0x00000000\"},\"$0x37f7ebed\":{\"$data\":\"0x00000000\"},\"$0xd876c338\":{\"$data\":\"0x" + Hex(RealEstate)
                + "\"},\"$0xcfcdc72c\":0,\"$0x706a1287\":" + RealEstateX706.ToString(CultureInfo.InvariantCulture) + ",\"$0xa662d8be\":0,\"$0x818f6f6d\":"
                + balance.ToString(CultureInfo.InvariantCulture) + "}";
        }

        /// The checking ledger's purchase line for each garage Vice City Real Estate sells, amount 0 (nothing is paid).
        static byte[] WriteLedger(byte[] jsav, List<uint> sold, List<string> log)
        {
            var t = SectionText(jsav, SecLedger);
            var book = SaveMoney.Path(Parse(t), SaveMore.Script, K(SecLedger), "$0x45a134ec");
            var checking = book != null ? book[LedgerChecking] : null;
            if (checking == null || checking.Arr == null) throw new SaveException("the bank ledger is not where the editor expects it");
            var real = checking.Arr.Where(e => e.Obj != null && IsInt(e[KOwner]) && (L(e[KOwner]) == Lucia || L(e[KOwner]) == Lucia + 1)).ToList();
            if (real.Count == 0) { log.Add("bank ledger: no line written (the ledger has no entry yet)"); return jsav; }
            JNode last = null;
            foreach (var e in real) if (last == null || L(e[KEntry]) > L(last[KEntry])) last = e;
            long next = LedgerLists.Where(k => book[k] != null && book[k].Arr != null).SelectMany(k => book[k].Arr).Where(e => e.Obj != null).Max(e => L(e[KEntry])) + 1;
            long balance = L(last[KBalance]);
            var entries = sold.Select((p, i) => LedgerEntry(next + i, balance)).ToList();
            int drop = Math.Max(0, checking.Arr.Count + entries.Count - LedgerCap);
            var keep = checking.Arr.Skip(drop).Select(e => Tok(t, e)).ToList();
            var t2 = t.Substring(0, checking.Start + 1) + string.Join(",", keep.Concat(entries)) + t.Substring(checking.End - 1);
            var book2 = SaveMoney.Path(Parse(t2), SaveMore.Script, K(SecLedger), "$0x45a134ec");
            var c2 = book2 != null ? book2[LedgerChecking] : null;
            if (c2 == null || c2.Arr == null || !c2.Arr.Select(e => Tok(t2, e)).SequenceEqual(keep.Concat(entries))) throw Failed();
            if (t2.Substring(0, checking.Start) != t.Substring(0, checking.Start) || !t2.EndsWith(t.Substring(checking.End), StringComparison.Ordinal)) throw Failed();
            log.Add("bank ledger: " + entries.Count + " purchase line(s) of $0 from Vice City Real Estate" + (drop > 0 ? " (" + drop + " oldest line(s) dropped, as the game keeps 100)" : ""));
            return Put(jsav, SecLedger, t2);
        }

        // ================================================================ removing a car (garage._apply_removes)

        static List<Row> Subtree(View v, Row top)
        {
            var o = new List<Row> { top };
            var seen = new HashSet<long> { top.Guid };
            var stack = new Stack<long>();
            stack.Push(top.Guid);
            while (stack.Count > 0)
            {
                var g = stack.Pop();
                foreach (var c in v.KidsOf(g))
                    if (seen.Add(c.Guid)) { o.Add(c); stack.Push(c.Guid); }
            }
            return o;
        }

        static byte[] Remove(byte[] jsav, List<Target> targets, List<string> log)
        {
            var t = SectionText(jsav, SecInv);
            var v = MakeView(t);
            var mg = MainGarage(v);
            var recs = RecordList(Parse(SectionText(jsav, SecVeh))).Arr;
            var refs = KeyRefs(v);
            var recById = new Dictionary<uint, List<int>>();
            for (int i = 0; i < recs.Count; i++)
                if (recs[i].Obj != null && IsInt(recs[i][KRecId]))
                {
                    uint id = Low32(recs[i][KRecId].Num);
                    if (!recById.ContainsKey(id)) recById[id] = new List<int>();
                    recById[id].Add(i);
                }
            var chosen = new List<Row>();
            foreach (var d in targets)
            {
                Row row = null;
                foreach (var r in v.Vehicles)
                {
                    if (!d.BySpot) { if ((uint)(r.C(VKey) & M32) == d.Key) { row = r; break; } }
                    else
                    {
                        var at = Locate(v, r, mg);
                        if (at.HasSpot && at.Pid == d.Pid && at.Ambient == d.Ambient && at.K == d.K) { row = r; break; }
                    }
                }
                if (row != null && !chosen.Contains(row)) chosen.Add(row);
            }
            if (chosen.Count == 0) return jsav;                         // no such car: nothing to do
            var removed = new List<Row>();
            var dropRecs = new HashSet<int>();
            var lines = new List<string>();
            foreach (var row in chosen)
            {
                var sub = Subtree(v, row);
                foreach (var r in sub)
                {
                    if (r.List != 1 && r.List != 2) throw new SaveException("that car has parts outside the main and vehicle lists, which no game-written save has; nothing written");
                    if (!removed.Contains(r)) removed.Add(r);
                }
                uint key = (uint)(row.C(VKey) & M32);
                if (key != 0)
                {
                    int rc; refs.TryGetValue(key, out rc);
                    if (rc != 1 || !recById.ContainsKey(key) || recById[key].Count != 1) throw new SaveException("that car's record is used by another vehicle too; nothing written");
                    dropRecs.Add(recById[key][0]);
                }
                var at = Locate(v, row, mg);
                ModelInfo m; modelByItem.TryGetValue(row.Item, out m);
                lines.Add("vehicle removed: " + (m != null ? ModelLabel(m.Hash) : Hex(row.Item)) + (at.HasSpot ? " (" + PropertyLabel(at.Pid) + ", spot " + (at.K + 1) + ")" : " (" + at.Where + ")") + ", " + sub.Count + " row(s)");
            }
            // the layout after: per list the dropped positions, the kept rows, the ParentGuids kept and the Items re-numbered
            var drop = new Dictionary<int, HashSet<int>>();
            foreach (var r in removed) { if (!drop.ContainsKey(r.List)) drop[r.List] = new HashSet<int>(); drop[r.List].Add(r.Pos); }
            Func<int, HashSet<int>> dropOf = li => drop.ContainsKey(li) ? drop[li] : new HashSet<int>();
            var kept = new Dictionary<int, List<Row>>();
            for (int li = 1; li <= Lists.Length; li++) kept[li] = v.Rows.Where(r => r.List == li && !dropOf(li).Contains(r.Pos)).ToList();
            Func<int, int, int> newPos = (li, p) => p - dropOf(li).Count(x => x < p);
            var keptGuids = new HashSet<long>(kept.Values.SelectMany(x => x).Select(r => r.ParentGuid));
            var newParents = v.Parents.Where(g => keptGuids.Contains(g)).ToList();
            var npi = new Dictionary<long, int>();
            for (int i = 0; i < newParents.Count; i++) npi[newParents[i]] = i;
            var newItems = v.Items.Where(it => !dropOf((int)(it & 0xf)).Contains((int)(it >> 4))).Select(it => ((long)newPos((int)(it & 0xf), (int)(it >> 4)) << 4) | (it & 0xf)).ToList();
            Func<int, bool> pChanged = li => kept[li].Any(r => npi[r.ParentGuid] != r.Parent);
            var eds = new List<Splice>();
            var want = Snapshot(t, v.Inv);
            for (int li = 1; li <= Lists.Length; li++)
            {
                bool dropped = dropOf(li).Count > 0;
                if (!dropped && !pChanged(li)) continue;
                var obj = v.Inv[Lists[li - 1]];
                var wl = want.Lists[li - 1];
                for (int c = 0; c < wl.Count; c++)
                {
                    var key = wl[c].Key;
                    var col = obj[key];
                    var vals = Vals(col);
                    List<string> nt;
                    if (key == P) nt = kept[li].Select(r => npi[r.ParentGuid].ToString(CultureInfo.InvariantCulture)).ToList();
                    else if (dropped) nt = kept[li].Select(r => Tok(t, vals[r.Pos])).ToList();
                    else continue;
                    int s0, s1;
                    if (col.Arr != null) { s0 = col.Start + 1; s1 = col.End - 1; }
                    else
                    {
                        var dn = col["$data"];
                        if (dn == null || dn.Arr == null) throw Failed();
                        s0 = dn.Start + 1; s1 = dn.End - 1;
                        // a column left empty goes back to the form the game writes an empty one in, {"$content":"..."}
                        // without "$data" (Save Garage leaves "$data":[]), so taking out the only car restores the bytes
                        if (nt.Count == 0)
                        {
                            var ct = col["$content"];
                            if (ct == null || ct.Str == null || col.Obj.Count != 2 || !(ct.Start < dn.Start)) throw Failed();
                            eds.Add(new Splice { Start = col.Start, End = col.End, Value = "{\"$content\":" + Tok(t, ct) + "}" });
                            wl[c] = new KeyValuePair<string, List<string>>(key, nt);
                            continue;
                        }
                    }
                    eds.Add(new Splice { Start = s0, End = s1, Value = string.Join(",", nt) });
                    wl[c] = new KeyValuePair<string, List<string>>(key, nt);
                }
            }
            var itd = v.Inv[KItems]["$data"]; var pad = v.Inv[KParents]["$data"];
            eds.Add(new Splice { Start = itd.Start + 1, End = itd.End - 1, Value = string.Join(",", newItems.Select(x => x.ToString(CultureInfo.InvariantCulture))) });
            var keepSet = new HashSet<long>(newParents);
            var ptoks = pad.Arr.Where((x, i) => keepSet.Contains(v.Parents[i])).Select(x => Tok(t, x)).ToList();
            eds.Add(new Splice { Start = pad.Start + 1, End = pad.End - 1, Value = string.Join(",", ptoks) });
            want.Items = newItems.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToList();
            want.Parents = newParents.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToList();
            var t2 = ApplySplices(t, eds);
            VerifyInventory(v, t2, want);
            var o = Put(jsav, SecInv, t2);
            if (dropRecs.Count > 0)
            {
                var vt = SectionText(o, SecVeh);
                var arr = RecordList(Parse(vt));
                var keepRecs = arr.Arr.Where((x, i) => !dropRecs.Contains(i)).Select(x => Tok(vt, x)).ToList();
                var vt2 = vt.Substring(0, arr.Start + 1) + string.Join(",", keepRecs) + vt.Substring(arr.End - 1);
                var arr2 = RecordList(Parse(vt2));
                if (!arr2.Arr.Select(x => Tok(vt2, x)).SequenceEqual(keepRecs) || vt2.Substring(0, arr.Start) != vt.Substring(0, arr.Start)
                    || !vt2.EndsWith(vt.Substring(arr.End), StringComparison.Ordinal)) throw Failed();
                o = Put(o, SecVeh, vt2);
            }
            log.AddRange(lines);
            return o;
        }

        // ================================================================ apply

        /// The save with the edit made: removals first (their spots are free for the adds), then the garages given,
        /// the cars added, the plates and upgrades; the stats, unlock lists, ledger, compendium and 100% figure follow.
        /// Everything asked that the save has already is skipped, so applying the same edit again changes nothing.
        public static byte[] Apply(byte[] jsav, VehiclesEdit e, List<string> log)
        {
            Init();
            if (e == null || !e.Any) return jsav;
            var q = Check(e);
            var o = jsav;
            if (q.Remove.Count > 0) o = Remove(o, q.Remove, log);
            if (q.Give.Count == 0 && q.Add.Count == 0 && q.Plates.Count == 0 && q.Ups.Count == 0) return o;
            var t = SectionText(o, SecInv);
            var v = MakeView(t);
            var ctx = MakeContext(o, v);
            List<uint> gives; List<AddReq> adds;
            Plan(q, v, out gives, out adds);
            var recs = RecordList(Parse(SectionText(o, SecVeh))).Arr;
            var plates = PlanPlates(q, v, recs);
            var ups = PlanUpgrades(q, v, recs);
            if (gives.Count == 0 && adds.Count == 0 && plates.Count == 0 && ups.Count == 0) return o;
            var b = Build(v, ctx, gives, adds, ups);
            if (b.Rows.Count > 0 && v.Items.Count + b.Rows.Count > ItemMax) throw new SaveException("Lucia's inventory would pass " + ItemMax + " rows; nothing written");
            if (b.Rows.Count > 0 && v.Vehicles.Count + b.Rows.Count(r => r.List == 2) > MaxVehicles) throw new SaveException("more than " + MaxVehicles + " vehicles (the phone lists 40); nothing written");
            var lines = new List<string>();
            // the inventory
            if (b.Rows.Count > 0) o = Put(o, SecInv, WriteInventory(v, b.Rows));
            // the records: plates and upgrades in place, then the new ones
            if (b.Records.Count > 0 || plates.Count > 0 || ups.Any(u => u.Words.Count > 0))
                o = Put(o, SecVeh, WriteRecords(SectionText(o, SecVeh), plates, ups, b.Records, lines));
            foreach (var p in plates)
            {
                var r = v.ByGuid[p.Guid]; ModelInfo m; modelByItem.TryGetValue(r.Item, out m);
                lines.Add("plate: " + (m != null ? ModelLabel(m.Hash) : Hex(r.Item)) + " (" + PropertyLabel(p.Pid) + ", spot " + (p.K + 1) + "): " + p.From + " -> " + p.To);
            }
            foreach (var u in ups)
                lines.Add("upgrades: " + (u.Model != null ? ModelLabel(u.Model.Hash) : Hex(u.Key)) + " (" + PropertyLabel(u.Pid) + ", spot " + (u.K + 1) + "): " + string.Join(", ", u.Add.Select(x => UpgradeLabels[x])));
            // the unlock lists: the state the game gives a property once owned
            var changes = new Dictionary<int, List<long[]>>();
            foreach (var pid in gives)
            {
                var p = propById[pid];
                List<Hit> hits;
                string extra = "";
                if (p.State >= 0 && ctx.Unlock.TryGetValue(pid, out hits) && hits.Count == 1 && hits[0].State != p.State)
                {
                    if (!changes.ContainsKey(hits[0].Section)) changes[hits[0].Section] = new List<long[]>();
                    changes[hits[0].Section].Add(new long[] { hits[0].Pos, hits[0].State, p.State });
                    extra = ", unlock state " + hits[0].State + " -> " + p.State;
                }
                lines.Insert(gives.IndexOf(pid), "garage given: " + PropertyLabel(pid) + extra);
            }
            foreach (var kv in changes) o = WriteUnlock(o, kv.Key, kv.Value);
            // the stats: propertiesowned, and ownednow.<model>_base_spec for each car added
            var st = new Stats(SectionText(o, SecStat));
            int counted = gives.Count(p => propById[p].Counted);
            if (counted > 0)
            {
                var c = st.Find("propertiesowned", 0);
                if (c != null) { var old = st.Value(c).Value; st.Set(c, old + counted); lines.Add("properties owned: " + old + " -> " + (old + counted)); }
            }
            foreach (var a in adds)
            {
                var m = modelByHash[a.Model];
                var c = m.Name.Length > 0 ? st.Find("ownednow", H(m.Name + "_base_spec")) : null;
                lines.Add("vehicle added: " + ModelLabel(a.Model) + " (" + PropertyLabel(a.Gar.Pid) + ", spot " + (a.At + 1) + " of " + a.Gar.Capacity + "), record " + Hex(b.Keys[a])
                    + ", plate " + PlateText(a.Plate ?? PlateBytes(DonorPlate)));
                if (c != null && c.Type == "bool" && st.Value(c).Value == 0) { st.Set(c, 1); lines.Add("stat ownednow." + m.Name + "_base_spec: false -> true"); }
            }
            o = WriteStats(o, st);
            // the ledger
            var sold = q.Ledger ? gives.Where(p => propById[p].Sold).ToList() : new List<uint>();
            if (sold.Count > 0) o = WriteLedger(o, sold, lines);
            log.AddRange(lines);
            // the compendium: every owned model is discovered in game-written saves; list the ones it lacks
            if (adds.Count > 0)
            {
                var names = new List<string>();
                string ct = SectionText(o, SecComp);
                var listed = new HashSet<uint>();
                try
                {
                    var list = SaveMoney.Path(Parse(ct), SaveMore.Code, K(SecComp), K(JE("DiscoverableMemoryData")));
                    foreach (var en in list.Arr) if (en[K(JE("DiscoverableType"))].Num == "3") foreach (var x in Vals(en[K(JE("NameHashes"))])) listed.Add(Low32(x.Num));
                }
                catch (Exception) { throw new SaveException("the compendium is not laid out as the editor expects"); }
                foreach (var a in adds)
                {
                    var n = modelByHash[a.Model].Name;
                    if (pages.ContainsKey(n) && !listed.Contains(CompKey(n)) && !names.Contains(n)) names.Add(n);
                }
                if (names.Count > 0)
                {
                    o = Compendium(o, names, log);
                    // the overall 100% figure, worked out again (checklist.apply recompute), only when the compendium grew
                    var st2 = new Stats(SectionText(o, SecStat));
                    if (st2.Find("totalprogressmade", 0) == null) throw new SaveException("the 100% figure is not where the editor expects it");
                    RefreshOverall(st2);
                    if (st2.Changed) { o = WriteStats(o, st2); log.Add("100% completion figure worked out again"); }
                }
            }
            return o;
        }
    }
}
