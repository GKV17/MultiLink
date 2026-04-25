using System.IO;
using System.Text;

namespace Core
{

    public class PsDatabase : IDisposable
    {
        private FileStream _prdStream;
        private BinaryReader _prdReader;
        private BinaryWriter _prdWriter;

        private FileStream _prsStream;
        private BinaryReader _prsReader;
        private BinaryWriter _prsWriter;

        private PrdHeader _prdHdr;
        private PrsHeader _prsHdr;

        public bool IsOpen { get; private set; }
        public string PrdPath { get; private set; }
        public string PrsPath { get; private set; }


        public void Create(string prdPath, short dataLen, string prsPath = null)
        {
            PrdPath = EnsureExt(prdPath, ".prd");
            PrsPath = prsPath != null ? EnsureExt(prsPath, ".prs")
                                      : Path.ChangeExtension(PrdPath, ".prs");

            // --- .prd ---
            _prdStream = new FileStream(PrdPath, FileMode.Create, FileAccess.ReadWrite);
            _prdReader = new BinaryReader(_prdStream, Encoding.UTF8, true);
            _prdWriter = new BinaryWriter(_prdStream, Encoding.UTF8, true);

            _prdHdr = new PrdHeader
            {
                DataLen = dataLen,
                FirstPtr = FileConstants.NULL_PTR,
                PrsName = Path.GetFileName(PrsPath)
            };
            _prdHdr.FreePtr = _prdHdr.FirstRecordOffset;
            BinaryFileHelper.WritePrdHeader(_prdWriter, _prdHdr);

            // --- .prs ---
            _prsStream = new FileStream(PrsPath, FileMode.Create, FileAccess.ReadWrite);
            _prsReader = new BinaryReader(_prsStream, Encoding.UTF8, true);
            _prsWriter = new BinaryWriter(_prsStream, Encoding.UTF8, true);

            _prsHdr = new PrsHeader
            {
                FirstPtr = FileConstants.NULL_PTR,
                FreePtr = FileConstants.PRS_HEADER_SIZE
            };
            BinaryFileHelper.WritePrsHeader(_prsWriter, _prsHdr);

            IsOpen = true;
        }

    
        public void Open(string prdPath)
        {
            PrdPath = EnsureExt(prdPath, ".prd");

            _prdStream = new FileStream(PrdPath, FileMode.Open, FileAccess.ReadWrite);
            _prdReader = new BinaryReader(_prdStream, Encoding.UTF8, true);
            _prdWriter = new BinaryWriter(_prdStream, Encoding.UTF8, true);

            _prdHdr = BinaryFileHelper.ReadPrdHeader(_prdReader);

            PrsPath = Path.Combine(Path.GetDirectoryName(PrdPath) ?? "", _prdHdr.PrsName);
            if (!File.Exists(PrsPath))
                throw new FileNotFoundException($"Файл спецификаций не найден: {PrsPath}");

            _prsStream = new FileStream(PrsPath, FileMode.Open, FileAccess.ReadWrite);
            _prsReader = new BinaryReader(_prsStream, Encoding.UTF8, true);
            _prsWriter = new BinaryWriter(_prsStream, Encoding.UTF8, true);
            _prsHdr = BinaryFileHelper.ReadPrsHeader(_prsReader);

            IsOpen = true;
        }

        public void Close()
        {
            _prdWriter?.Flush(); _prdStream?.Close();
            _prsWriter?.Flush(); _prsStream?.Close();
            IsOpen = false;
        }

        public void Dispose() => Close();

        public List<PrdRecord> GetAllPrdRecords()
        {
            var list = new List<PrdRecord>();
            int recSize = _prdHdr.RecordSize;
            long pos = _prdHdr.FirstRecordOffset;
            while (pos + recSize <= _prdStream.Length)
            {
                var rec = BinaryFileHelper.ReadPrdRecord(_prdReader, (int)pos, _prdHdr.DataLen);
                list.Add(rec);
                pos += recSize;
            }
            return list;
        }

        public List<PrdRecord> GetLinkedPrdRecords()
        {
            var list = new List<PrdRecord>();
            int ptr = _prdHdr.FirstPtr;
            var visited = new HashSet<int>();
            while (ptr != FileConstants.NULL_PTR)
            {
                if (visited.Contains(ptr)) break;
                visited.Add(ptr);
                var rec = BinaryFileHelper.ReadPrdRecord(_prdReader, ptr, _prdHdr.DataLen);
                list.Add(rec);
                ptr = rec.NextPtr;
            }
            return list;
        }

        public List<PrsRecord> GetAllPrsRecords()
        {
            var list = new List<PrsRecord>();
            long pos = _prsHdr.FirstRecordOffset;
            while (pos + FileConstants.PRS_RECORD_SIZE <= _prsStream.Length)
            {
                var rec = BinaryFileHelper.ReadPrsRecord(_prsReader, (int)pos);
                list.Add(rec);
                pos += FileConstants.PRS_RECORD_SIZE;
            }
            return list;
        }

        public List<PrsRecord> GetSpecRecords(int specHeadPtr)
        {
            var list = new List<PrsRecord>();
            int ptr = specHeadPtr;
            var visited = new HashSet<int>();
            while (ptr != FileConstants.NULL_PTR)
            {
                if (visited.Contains(ptr)) break;
                visited.Add(ptr);
                var rec = BinaryFileHelper.ReadPrsRecord(_prsReader, ptr);
                if (!rec.IsDeleted) list.Add(rec);
                ptr = rec.NextPtr;
            }
            return list;
        }

        public PrdRecord FindByName(string name)
        {
            return GetLinkedPrdRecords().FirstOrDefault(
                r => !r.IsDeleted && r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        public PrdRecord FindByNameAll(string name)
        {
            return GetAllPrdRecords().FirstOrDefault(
                r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        public void InputComponent(string name, ComponentType type)
        {
            if (name.Length > _prdHdr.DataLen - 1)
                throw new ArgumentException($"Имя слишком длинное (макс. {_prdHdr.DataLen - 1} символов)");

            if (FindByNameAll(name) != null)
                throw new InvalidOperationException($"Компонент '{name}' уже существует");

            int offset = AllocatePrdRecord();
            var rec = new PrdRecord
            {
                FileOffset = offset,
                DelBit = 0,
                SpecPtr = (type == ComponentType.Part) ? FileConstants.NULL_PTR : FileConstants.NULL_PTR,
                NextPtr = FileConstants.NULL_PTR,
                Name = name,
                Type = type
            };

            BinaryFileHelper.WritePrdRecord(_prdWriter, rec, _prdHdr.DataLen);
            _prdHdr.FreePtr += _prdHdr.RecordSize;
            InsertSorted(rec);
            BinaryFileHelper.WritePrdHeader(_prdWriter, _prdHdr);
        }


        public void InputSpec(string parentName, string childName, short qty = 1)
        {
            var parent = FindByName(parentName)
                ?? throw new InvalidOperationException($"Компонент '{parentName}' не найден");
            if (parent.Type == ComponentType.Part)
                throw new InvalidOperationException("Деталь не может иметь спецификацию");

            var child = FindByName(childName)
                ?? throw new InvalidOperationException($"Комплектующее '{childName}' не найдено");

            var specs = GetAllPrsRecords()
                .Where(s => !s.IsDeleted && s.ItemPtr == child.FileOffset)
                .ToList();

            int ptr = parent.SpecPtr;
            while (ptr != FileConstants.NULL_PTR)
            {
                var s = BinaryFileHelper.ReadPrsRecord(_prsReader, ptr);
                if (!s.IsDeleted && s.ItemPtr == child.FileOffset)
                    throw new InvalidOperationException($"'{childName}' уже в спецификации '{parentName}'");
                ptr = s.NextPtr;
            }

            int offset = AllocatePrsRecord();
            var rec = new PrsRecord
            {
                FileOffset = offset,
                DelBit = 0,
                ItemPtr = child.FileOffset,
                Qty = qty,
                NextPtr = FileConstants.NULL_PTR
            };

            if (parent.SpecPtr == FileConstants.NULL_PTR)
            {
                parent.SpecPtr = offset;
                BinaryFileHelper.WritePrdRecord(_prdWriter, parent, _prdHdr.DataLen);
                BinaryFileHelper.WritePrsRecord(_prsWriter, rec);
            }
            else
            {
                int p = parent.SpecPtr;
                PrsRecord last = null;
                while (p != FileConstants.NULL_PTR)
                {
                    last = BinaryFileHelper.ReadPrsRecord(_prsReader, p);
                    if (last.NextPtr == FileConstants.NULL_PTR) break;
                    p = last.NextPtr;
                }
                last.NextPtr = offset;
                BinaryFileHelper.WritePrsRecord(_prsWriter, last);
                BinaryFileHelper.WritePrsRecord(_prsWriter, rec);
            }

            _prsHdr.FreePtr += FileConstants.PRS_RECORD_SIZE;
            BinaryFileHelper.WritePrsHeader(_prsWriter, _prsHdr);
        }


        public void DeleteComponent(string name)
        {
            var rec = FindByName(name)
                ?? throw new InvalidOperationException($"Компонент '{name}' не найден");
            var allPrs = GetAllPrsRecords();

            foreach (var s in allPrs.Where(s => !s.IsDeleted && s.ItemPtr == rec.FileOffset))
            { s.DelBit = 1; BinaryFileHelper.WritePrsRecord(_prsWriter, s); }

            rec.DelBit = 1;
            BinaryFileHelper.WritePrdRecord(_prdWriter, rec, _prdHdr.DataLen);
            RemoveFromPrdChain(rec);
            BinaryFileHelper.WritePrdHeader(_prdWriter, _prdHdr);
        }


        public void DeleteSpec(string parentName, string childName)
        {
            var parent = FindByName(parentName)
                ?? throw new InvalidOperationException($"Компонент '{parentName}' не найден");
            if (parent.Type == ComponentType.Part)
                throw new InvalidOperationException("Деталь не имеет спецификации");

            var child = FindByName(childName)
                ?? throw new InvalidOperationException($"Комплектующее '{childName}' не найдено");

            int prev = FileConstants.NULL_PTR;
            int ptr = parent.SpecPtr;
            while (ptr != FileConstants.NULL_PTR)
            {
                var s = BinaryFileHelper.ReadPrsRecord(_prsReader, ptr);
                if (!s.IsDeleted && s.ItemPtr == child.FileOffset)
                {
                    s.DelBit = 1;
                    BinaryFileHelper.WritePrsRecord(_prsWriter, s);

                    if (prev == FileConstants.NULL_PTR)
                    {
                        parent.SpecPtr = s.NextPtr;
                        BinaryFileHelper.WritePrdRecord(_prdWriter, parent, _prdHdr.DataLen);
                    }
                    else
                    {
                        var prevRec = BinaryFileHelper.ReadPrsRecord(_prsReader, prev);
                        prevRec.NextPtr = s.NextPtr;
                        BinaryFileHelper.WritePrsRecord(_prsWriter, prevRec);
                    }
                    return;
                }
                prev = ptr;
                ptr = s.NextPtr;
            }
            throw new InvalidOperationException($"'{childName}' не найден в спецификации '{parentName}'");
        }


        public void Restore(string name)
        {
            if (name == "*")
            {
                RestoreAll();
                return;
            }

            var all = GetAllPrdRecords();
            var rec = all.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (rec == null)
                throw new InvalidOperationException($"Компонент '{name}' не найден");

            rec.DelBit = 0;
            BinaryFileHelper.WritePrdRecord(_prdWriter, rec, _prdHdr.DataLen);

            InsertSorted(rec);

            RestorePrsChain(rec.SpecPtr);
            BinaryFileHelper.WritePrdHeader(_prdWriter, _prdHdr);
        }

        private void RestoreAll()
        {
           
            var all = GetAllPrdRecords();
            foreach (var r in all.Where(r => r.IsDeleted))
            {
                r.DelBit = 0;
                BinaryFileHelper.WritePrdRecord(_prdWriter, r, _prdHdr.DataLen);
            }
            
            _prdHdr.FirstPtr = FileConstants.NULL_PTR;
            var sorted = all.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
            int prev = FileConstants.NULL_PTR;
            foreach (var r in sorted)
            {
                r.NextPtr = FileConstants.NULL_PTR;
                if (prev == FileConstants.NULL_PTR)
                    _prdHdr.FirstPtr = r.FileOffset;
                else
                {
                    var prevRec = BinaryFileHelper.ReadPrdRecord(_prdReader, prev, _prdHdr.DataLen);
                    prevRec.NextPtr = r.FileOffset;
                    BinaryFileHelper.WritePrdRecord(_prdWriter, prevRec, _prdHdr.DataLen);
                }
                BinaryFileHelper.WritePrdRecord(_prdWriter, r, _prdHdr.DataLen);
                prev = r.FileOffset;
            }
            BinaryFileHelper.WritePrdHeader(_prdWriter, _prdHdr);

            // Снять биты удаления .prs
            var allPrs = GetAllPrsRecords();
            foreach (var s in allPrs.Where(s => s.IsDeleted))
            {
                s.DelBit = 0;
                BinaryFileHelper.WritePrsRecord(_prsWriter, s);
            }
        }

        private void RestorePrsChain(int headPtr)
        {
            int ptr = headPtr;
            while (ptr != FileConstants.NULL_PTR)
            {
                var s = BinaryFileHelper.ReadPrsRecord(_prsReader, ptr);
                s.DelBit = 0;
                BinaryFileHelper.WritePrsRecord(_prsWriter, s);
                ptr = s.NextPtr;
            }
        }
        public void Truncate()
        {
            // --- Перестроить .prd ---
            var activePrd = GetAllPrdRecords().Where(r => !r.IsDeleted)
                            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();

            int recSize = _prdHdr.RecordSize;
            int pos = _prdHdr.FirstRecordOffset;


            var prdMap = new Dictionary<int, int>();
            foreach (var r in activePrd)
            {
                prdMap[r.FileOffset] = pos;
                r.FileOffset = pos;
                pos += recSize;
            }

            var activePrs = GetAllPrsRecords().Where(r => !r.IsDeleted).ToList();
            int prsPos = _prsHdr.FirstRecordOffset;
            var prsMap = new Dictionary<int, int>();
            foreach (var s in activePrs)
            {
                prsMap[s.FileOffset] = prsPos;
                s.FileOffset = prsPos;
                prsPos += FileConstants.PRS_RECORD_SIZE;
            }

            for (int i = 0; i < activePrs.Count; i++)
            {
                var s = activePrs[i];
                s.ItemPtr = prdMap.TryGetValue(s.ItemPtr, out int ni) ? ni : FileConstants.NULL_PTR;
                s.NextPtr = (i + 1 < activePrs.Count)
                            ? activePrs[i + 1].FileOffset
                            : FileConstants.NULL_PTR;
            }

            var specChains = new Dictionary<int, List<PrsRecord>>(); 
            foreach (var r in activePrd)
            {
                specChains[r.FileOffset] = new List<PrsRecord>();
            }
            var oldAll = GetAllPrdRecords().Where(r => !r.IsDeleted).ToList();

          
            _prdStream.SetLength(_prdHdr.FirstRecordOffset);
            _prsStream.SetLength(_prsHdr.FirstRecordOffset);

            
            _prdHdr.FirstPtr = activePrd.Count > 0 ? activePrd[0].FileOffset : FileConstants.NULL_PTR;
            for (int i = 0; i < activePrd.Count; i++)
            {
                activePrd[i].NextPtr = (i + 1 < activePrd.Count)
                    ? activePrd[i + 1].FileOffset
                    : FileConstants.NULL_PTR;
              
                if (activePrd[i].SpecPtr != FileConstants.NULL_PTR)
                {
                }
                BinaryFileHelper.WritePrdRecord(_prdWriter, activePrd[i], _prdHdr.DataLen);
            }
            _prdHdr.FreePtr = pos;
            BinaryFileHelper.WritePrdHeader(_prdWriter, _prdHdr);

            
            _prsHdr.FirstPtr = activePrs.Count > 0 ? activePrs[0].FileOffset : FileConstants.NULL_PTR;
            for (int i = 0; i < activePrs.Count; i++)
            {
                activePrs[i].NextPtr = (i + 1 < activePrs.Count)
                    ? activePrs[i + 1].FileOffset
                    : FileConstants.NULL_PTR;
                BinaryFileHelper.WritePrsRecord(_prsWriter, activePrs[i]);
            }
            _prsHdr.FreePtr = prsPos;
            BinaryFileHelper.WritePrsHeader(_prsWriter, _prsHdr);

            _prdWriter.Flush();
            _prsWriter.Flush();
        }

        public string PrintComponent(string name, string indent = "")
        {
            var rec = FindByName(name)
                ?? throw new InvalidOperationException($"Компонент '{name}' не найден");
            if (rec.Type == ComponentType.Part)
                throw new InvalidOperationException("Деталь не имеет спецификации");
            var sb = new StringBuilder();
            sb.AppendLine(indent + rec.Name);
            PrintSpec(rec, sb, indent + "|  ");
            return sb.ToString();
        }

        private void PrintSpec(PrdRecord parent, StringBuilder sb, string indent)
        {
            var specs = GetSpecRecords(parent.SpecPtr);
            foreach (var s in specs)
            {
                var child = BinaryFileHelper.ReadPrdRecord(_prdReader, s.ItemPtr, _prdHdr.DataLen);
                sb.AppendLine(indent + child.Name + (s.Qty > 1 ? $" x{s.Qty}" : ""));
                if (child.Type != ComponentType.Part)
                    PrintSpec(child, sb, indent + "|  ");
            }
        }
        public string PrintAll()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{"Наименование",-30} {"Тип",-10}");
            sb.AppendLine(new string('-', 42));
            foreach (var r in GetLinkedPrdRecords())
            {
                string typeName = r.Type switch
                {
                    ComponentType.Product => "Изделие",
                    ComponentType.Node => "Узел",
                    ComponentType.Part => "Деталь",
                    _ => "?"
                };
                sb.AppendLine($"{r.Name,-30} {typeName,-10}");
            }
            return sb.ToString();
        }

        private void InsertSorted(PrdRecord newRec)
        {
            RemoveFromPrdChain(newRec);

            int ptr = _prdHdr.FirstPtr;
            int prev = FileConstants.NULL_PTR;

            while (ptr != FileConstants.NULL_PTR)
            {
                var cur = BinaryFileHelper.ReadPrdRecord(_prdReader, ptr, _prdHdr.DataLen);
                if (string.Compare(newRec.Name, cur.Name, StringComparison.OrdinalIgnoreCase) <= 0)
                    break;
                prev = ptr;
                ptr = cur.NextPtr;
            }

            newRec.NextPtr = ptr;
            BinaryFileHelper.WritePrdRecord(_prdWriter, newRec, _prdHdr.DataLen);

            if (prev == FileConstants.NULL_PTR)
                _prdHdr.FirstPtr = newRec.FileOffset;
            else
            {
                var prevRec = BinaryFileHelper.ReadPrdRecord(_prdReader, prev, _prdHdr.DataLen);
                prevRec.NextPtr = newRec.FileOffset;
                BinaryFileHelper.WritePrdRecord(_prdWriter, prevRec, _prdHdr.DataLen);
            }
        }

        private void RemoveFromPrdChain(PrdRecord target)
        {
            int ptr = _prdHdr.FirstPtr;
            int prev = FileConstants.NULL_PTR;
            while (ptr != FileConstants.NULL_PTR)
            {
                var cur = BinaryFileHelper.ReadPrdRecord(_prdReader, ptr, _prdHdr.DataLen);
                if (cur.FileOffset == target.FileOffset)
                {
                    if (prev == FileConstants.NULL_PTR)
                        _prdHdr.FirstPtr = cur.NextPtr;
                    else
                    {
                        var prevRec = BinaryFileHelper.ReadPrdRecord(_prdReader, prev, _prdHdr.DataLen);
                        prevRec.NextPtr = cur.NextPtr;
                        BinaryFileHelper.WritePrdRecord(_prdWriter, prevRec, _prdHdr.DataLen);
                    }
                    return;
                }
                prev = ptr;
                ptr = cur.NextPtr;
            }
        }

        private int AllocatePrdRecord()
        {
            int offset = _prdHdr.FreePtr;
            
            _prdStream.SetLength(Math.Max(_prdStream.Length, offset + _prdHdr.RecordSize));
            return offset;
        }

        private int AllocatePrsRecord()
        {
            int offset = _prsHdr.FreePtr;
            _prsStream.SetLength(Math.Max(_prsStream.Length, offset + FileConstants.PRS_RECORD_SIZE));
            return offset;
        }

        private static string EnsureExt(string path, string ext)
        {
            if (!path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                return Path.ChangeExtension(path, ext);
            return path;
        }
    }
}