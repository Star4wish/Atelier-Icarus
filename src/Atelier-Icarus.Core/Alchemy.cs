using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>Numeric values are the Barrel Wisdom component codes: 1 ice, 2 wind, 3 lightning, 4 fire, 5 light.</summary>
    public enum ElementCode : byte { None = 0, Ice = 1, Wind = 2, Lightning = 3, Fire = 4, Light = 5 }

    /// <summary>A 3x3 alchemy component. Bits are row-major (bit 0 = top-left).</summary>
    public sealed class ComponentPiece
    {
        public string Code { get; private set; }
        public ElementCode Element { get; private set; }
        public ushort OccupiedMask { get; private set; }
        public ushort LinkMask { get; private set; }
        public int CellCount { get { return CountBits(OccupiedMask); } }
        public int LinkCellCount { get { return CountBits(LinkMask); } }

        private ComponentPiece() { }

        public static ComponentPiece Parse(string code)
        {
            if (code == null || code.Length != 10) throw new FormatException("Component code must be 10 characters.");
            ElementCode el = (ElementCode)(code[0] - '0');
            if (el < ElementCode.Ice || el > ElementCode.Light) throw new FormatException("Component element must be 1..5.");
            ushort occ = 0, lnk = 0;
            for (int i = 0; i < 9; i++)
            {
                char ch = code[i + 1];
                if (ch != '0' && ch != '1' && ch != '2') throw new FormatException("Component cells must be 0,1,2.");
                if (ch != '0') occ |= (ushort)(1 << i);
                if (ch == '2') lnk |= (ushort)(1 << i);
            }
            if (occ == 0) throw new FormatException("Component cannot be empty.");
            return new ComponentPiece { Code = code, Element = el, OccupiedMask = occ, LinkMask = lnk };
        }

        public static ComponentPiece SingleCell(ElementCode element, bool link = false)
        {
            if (element < ElementCode.Ice || element > ElementCode.Light) throw new ArgumentOutOfRangeException(nameof(element));
            return Parse(((int)element).ToString() + (link ? "2" : "1") + "00000000");
        }

        public ComponentPiece Orient(int rotationDegrees, bool mirrorHorizontal = false)
        {
            int rot = ((rotationDegrees % 360) + 360) % 360;
            if (rot % 90 != 0) throw new ArgumentException("Only 90 degree rotations are supported.", nameof(rotationDegrees));
            int steps = rot / 90;
            ushort occ = 0, lnk = 0;
            for (int i = 0; i < 9; i++)
            {
                if ((OccupiedMask & (1 << i)) == 0) continue;
                int r = i / 3, c = i % 3;
                if (mirrorHorizontal) c = 2 - c;
                for (int s = 0; s < steps; s++) { int nr = c; int nc = 2 - r; r = nr; c = nc; }
                int j = r * 3 + c;
                occ |= (ushort)(1 << j);
                if ((LinkMask & (1 << i)) != 0) lnk |= (ushort)(1 << j);
            }
            return new ComponentPiece { Code = Code, Element = Element, OccupiedMask = occ, LinkMask = lnk };
        }

        public static int CountBits(int mask)
        {
            int n = 0;
            for (int i = 0; i < 16; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }
    }

    public sealed class PanelTemplate
    {
        public string Id { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        private readonly bool[] blocked;
        private readonly ElementCode[] hints;

        public PanelTemplate(string id, int width, int height, bool[] blocked = null, ElementCode[] hints = null)
        {
            if (width < 1 || height < 1 || width * height > 49) throw new ArgumentOutOfRangeException("Panel dimensions must be within 1..49 cells.");
            Id = id ?? "panel"; Width = width; Height = height;
            this.blocked = new bool[width * height];
            this.hints = new ElementCode[width * height];
            if (blocked != null) { if (blocked.Length != this.blocked.Length) throw new ArgumentException("blocked mask length"); Array.Copy(blocked, this.blocked, blocked.Length); }
            if (hints != null) { if (hints.Length != this.hints.Length) throw new ArgumentException("hint length"); Array.Copy(hints, this.hints, hints.Length); }
        }

        public static PanelTemplate Standard(int size, bool restricted = false)
        {
            if (size < 1 || size > 7) throw new ArgumentOutOfRangeException(nameof(size));
            bool[] blocked = null;
            // Official manual depicts a 5x5 restricted example with holes at row4 col1 and row4 col5 (1-based).
            if (restricted && size == 5) { blocked = new bool[25]; blocked[3 * 5 + 0] = true; blocked[3 * 5 + 4] = true; }
            if (restricted && size != 5) blocked = new bool[size * size]; // other masks are design data, not claimed original layouts
            return new PanelTemplate((restricted ? "restricted-" : "standard-") + size, size, size, blocked, null);
        }

        public bool IsBlocked(int row, int col) { return Inside(row, col) && blocked[row * Width + col]; }
        public ElementCode HintAt(int row, int col) { return Inside(row, col) ? hints[row * Width + col] : ElementCode.None; }
        public bool Inside(int row, int col) { return row >= 0 && col >= 0 && row < Height && col < Width; }
        public int TotalCells { get { return Width * Height; } }
        public int BlockedCells { get { int n = 0; for (int i = 0; i < blocked.Length; i++) if (blocked[i]) n++; return n; } }
        public PanelTemplate WithHint(int row, int col, ElementCode element)
        {
            var clone = new PanelTemplate(Id, Width, Height, (bool[])blocked.Clone(), (ElementCode[])hints.Clone());
            if (!clone.Inside(row, col)) throw new ArgumentOutOfRangeException();
            clone.hints[row * clone.Width + col] = element;
            return clone;
        }
    }

    public sealed class BoardPlacement
    {
        public int OwnerId { get; internal set; }
        public string PieceId { get; internal set; }
        public string SourceCode { get; internal set; }
        public int Row { get; internal set; }
        public int Col { get; internal set; }
        public int Rotation { get; internal set; }
        public bool Mirrored { get; internal set; }
    }

    public sealed class BoardAnalysis
    {
        public int[] Filled { get; set; }
        public int[] HintMatches { get; set; }
        public int[] LinkEdges { get; set; }
        public int FilledTotal { get; set; }
        public int FullRows { get; set; }
        public int FullCols { get; set; }
        public int FullLines { get { return FullRows + FullCols; } }
        public int UsableCells { get; set; }
        public double FillRatio { get { return UsableCells == 0 ? 0 : (double)FilledTotal / UsableCells; } }
    }

    /// <summary>Deterministic in-memory synthesis panel implementing v1.0/v1.1 board mechanics.</summary>
    public sealed class SynthesisBoard
    {
        public PanelTemplate Panel { get; private set; }
        private readonly ElementCode[] elements;
        private readonly bool[] links;
        private readonly int[] owners;
        private readonly Dictionary<int, BoardPlacement> placements = new Dictionary<int, BoardPlacement>();
        private int nextOwner;

        public SynthesisBoard(PanelTemplate panel)
        {
            Panel = panel ?? throw new ArgumentNullException(nameof(panel));
            elements = new ElementCode[panel.TotalCells];
            links = new bool[panel.TotalCells];
            owners = new int[panel.TotalCells];
            for (int i = 0; i < owners.Length; i++) owners[i] = -1;
        }

        public ICollection<BoardPlacement> Placements { get { return placements.Values; } }
        public IReadOnlyList<int> SnapshotOwners() { return (int[])owners.Clone(); }
        public IReadOnlyList<byte> SnapshotElements() { var a = new byte[elements.Length]; for (int i = 0; i < a.Length; i++) a[i] = (byte)elements[i]; return a; }
        public ElementCode ElementAt(int row, int col) { return Panel.Inside(row, col) ? elements[row * Panel.Width + col] : ElementCode.None; }
        public bool IsLinkAt(int row, int col) { return Panel.Inside(row, col) && links[row * Panel.Width + col]; }
        public int OwnerAt(int row, int col) { return Panel.Inside(row, col) ? owners[row * Panel.Width + col] : -1; }

        public bool CanPlace(ComponentPiece oriented, int row, int col)
        {
            if (oriented == null) return false;
            for (int i = 0; i < 9; i++)
            {
                if ((oriented.OccupiedMask & (1 << i)) == 0) continue;
                int r = row + i / 3, c = col + i % 3;
                if (!Panel.Inside(r, c) || Panel.IsBlocked(r, c)) return false;
            }
            return true;
        }

        /// <summary>
        /// Place a piece. Default overwrite removes every old piece that is touched; cellOnlyOverwrite implements the catalyst "divided" rule.
        /// Returns null when out of bounds / blocked; otherwise the new owner id (&gt;=0).
        /// </summary>
        public int? Place(string pieceId, ComponentPiece piece, int rotation, bool mirrorHorizontal, int row, int col, bool cellOnlyOverwrite = false)
        {
            var oriented = piece.Orient(rotation, mirrorHorizontal);
            if (!CanPlace(oriented, row, col)) return null;
            var touchedOwners = new HashSet<int>();
            for (int i = 0; i < 9; i++)
            {
                if ((oriented.OccupiedMask & (1 << i)) == 0) continue;
                int target = (row + i / 3) * Panel.Width + (col + i % 3);
                if (owners[target] >= 0) touchedOwners.Add(owners[target]);
            }
            if (cellOnlyOverwrite)
            {
                for (int i = 0; i < 9; i++)
                {
                    if ((oriented.OccupiedMask & (1 << i)) == 0) continue;
                    int target = (row + i / 3) * Panel.Width + (col + i % 3);
                    ClearCell(target);
                }
            }
            else
            {
                foreach (var owner in touchedOwners) RemoveOwner(owner);
            }
            int id = nextOwner++;
            for (int i = 0; i < 9; i++)
            {
                if ((oriented.OccupiedMask & (1 << i)) == 0) continue;
                int target = (row + i / 3) * Panel.Width + (col + i % 3);
                owners[target] = id;
                elements[target] = oriented.Element;
                links[target] = (oriented.LinkMask & (1 << i)) != 0;
            }
            placements[id] = new BoardPlacement { OwnerId = id, PieceId = pieceId ?? "piece", SourceCode = piece.Code, Row = row, Col = col, Rotation = ((rotation % 360) + 360) % 360, Mirrored = mirrorHorizontal };
            return id;
        }

        public bool RemoveOwner(int ownerId)
        {
            bool any = false;
            for (int i = 0; i < owners.Length; i++)
            {
                if (owners[i] == ownerId) { ClearCell(i); any = true; }
            }
            placements.Remove(ownerId);
            return any;
        }

        private void ClearCell(int index) { owners[index] = -1; elements[index] = ElementCode.None; links[index] = false; }

        /// <summary>TK01 元素调律: changes the whole placed component's element; keeps link flags.</summary>
        public bool ApplyElementTuning(int ownerId, ElementCode newElement)
        {
            if (newElement < ElementCode.Ice || newElement > ElementCode.Light || !placements.ContainsKey(ownerId)) return false;
            for (int i = 0; i < owners.Length; i++) if (owners[i] == ownerId) elements[i] = newElement;
            return true;
        }

        /// <summary>TK02 星结赋形: turns every still occupied cell of the placed component into a link (star) cell.</summary>
        public bool ApplyLinkMorph(int ownerId)
        {
            if (!placements.ContainsKey(ownerId)) return false;
            for (int i = 0; i < owners.Length; i++) if (owners[i] == ownerId) links[i] = true;
            return true;
        }

        public int CountUsableCells()
        {
            int n = 0;
            for (int i = 0; i < owners.Length; i++) if (!Panel.IsBlocked(i / Panel.Width, i % Panel.Width)) n++;
            return n;
        }

        public BoardAnalysis Analyze()
        {
            int w = Panel.Width, h = Panel.Height;
            var filled = new int[6]; var hints = new int[6]; var linkEdges = new int[6];
            int filledTotal = 0;
            for (int r = 0; r < h; r++)
                for (int c = 0; c < w; c++)
                {
                    int idx = r * w + c;
                    var el = elements[idx];
                    if (owners[idx] < 0 || el == ElementCode.None) continue;
                    filled[(int)el]++; filledTotal++;
                    if (Panel.HintAt(r, c) == el) hints[(int)el]++;
                    if (links[idx])
                    {
                        if (c + 1 < w && owners[idx + 1] >= 0 && links[idx + 1] && elements[idx + 1] == el) linkEdges[(int)el]++;
                        if (r + 1 < h && owners[idx + w] >= 0 && links[idx + w] && elements[idx + w] == el) linkEdges[(int)el]++;
                    }
                }
            int fullRows = 0, fullCols = 0;
            for (int r = 0; r < h; r++)
            {
                bool ok = true; ElementCode first = ElementCode.None;
                for (int c = 0; c < w; c++)
                {
                    int idx = r * w + c;
                    if (owners[idx] < 0 || elements[idx] == ElementCode.None) { ok = false; break; }
                    if (c == 0) first = elements[idx]; else if (elements[idx] != first) { ok = false; break; }
                }
                if (ok && first != ElementCode.None) fullRows++;
            }
            for (int c = 0; c < w; c++)
            {
                bool ok = true; ElementCode first = ElementCode.None;
                for (int r = 0; r < h; r++)
                {
                    int idx = r * w + c;
                    if (owners[idx] < 0 || elements[idx] == ElementCode.None) { ok = false; break; }
                    if (r == 0) first = elements[idx]; else if (elements[idx] != first) { ok = false; break; }
                }
                if (ok && first != ElementCode.None) fullCols++;
            }
            return new BoardAnalysis { Filled = filled, HintMatches = hints, LinkEdges = linkEdges, FilledTotal = filledTotal, FullRows = fullRows, FullCols = fullCols, UsableCells = CountUsableCells() };
        }
    }

    public static class ElementInfo
    {
        public static string Chinese(ElementCode e)
        {
            switch (e) { case ElementCode.Ice: return "冰"; case ElementCode.Wind: return "风"; case ElementCode.Lightning: return "雷"; case ElementCode.Fire: return "火"; case ElementCode.Light: return "光"; default: return "无"; }
        }
    }
}
