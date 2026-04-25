using System;
using System.IO;
using System.Reflection.PortableExecutable;
using System.Text;

namespace Core
{

    public static class BinaryFileHelper
    {
        public static void WritePrdHeader(BinaryWriter w, PrdHeader h)
        {
            w.BaseStream.Seek(0, SeekOrigin.Begin);
            w.Write(FileConstants.SIG0);
            w.Write(FileConstants.SIG1);
            w.Write(h.DataLen);
            w.Write(h.FirstPtr);
            w.Write(h.FreePtr);
            byte[] nameBytes = new byte[FileConstants.HDR_PRSNAME];
            byte[] src = Encoding.ASCII.GetBytes(h.PrsName);
            int len = Math.Min(src.Length, nameBytes.Length);
            Array.Copy(src, nameBytes, len);
            w.Write(nameBytes);
        }

        public static PrdHeader ReadPrdHeader(BinaryReader r)
        {
            r.BaseStream.Seek(0, SeekOrigin.Begin);
            byte s0 = r.ReadByte();
            byte s1 = r.ReadByte();
            if (s0 != FileConstants.SIG0 || s1 != FileConstants.SIG1)
                throw new InvalidDataException("Неверная сигнатура файла .prd");
            var h = new PrdHeader
            {
                DataLen = r.ReadInt16(),
                FirstPtr = r.ReadInt32(),
                FreePtr = r.ReadInt32(),
            };
            byte[] nameBytes = r.ReadBytes(FileConstants.HDR_PRSNAME);
            h.PrsName = Encoding.ASCII.GetString(nameBytes).TrimEnd('\0', ' ');
            return h;
        }

        public static void WritePrdRecord(BinaryWriter w, PrdRecord rec, int dataLen)
        {
            w.BaseStream.Seek(rec.FileOffset, SeekOrigin.Begin);
            w.Write(rec.DelBit);
            w.Write(rec.SpecPtr);
            w.Write(rec.NextPtr);
            byte[] data = new byte[dataLen];

            data[0] = (byte)rec.Type;
            byte[] nameBytes = Encoding.UTF8.GetBytes(rec.Name);
            int copyLen = Math.Min(nameBytes.Length, dataLen - 1);
            Array.Copy(nameBytes, 0, data, 1, copyLen);
            for (int i = 1 + copyLen; i < dataLen; i++) data[i] = (byte)' ';
            w.Write(data);
        }

        public static PrdRecord ReadPrdRecord(BinaryReader r, int offset, int dataLen)
        {
            r.BaseStream.Seek(offset, SeekOrigin.Begin);
            var rec = new PrdRecord { FileOffset = offset };
            rec.DelBit = r.ReadByte();
            rec.SpecPtr = r.ReadInt32();
            rec.NextPtr = r.ReadInt32();
            byte[] data = r.ReadBytes(dataLen);
            rec.Type = (ComponentType)data[0];
            rec.Name = Encoding.UTF8.GetString(data, 1, dataLen - 1).TrimEnd(' ');
            return rec;
        }


        public static void WritePrsHeader(BinaryWriter w, PrsHeader h)
        {
            w.BaseStream.Seek(0, SeekOrigin.Begin);
            w.Write(h.FirstPtr);
            w.Write(h.FreePtr);
        }

        public static PrsHeader ReadPrsHeader(BinaryReader r)
        {
            r.BaseStream.Seek(0, SeekOrigin.Begin);
            return new PrsHeader
            {
                FirstPtr = r.ReadInt32(),
                FreePtr = r.ReadInt32()
            };
        }

        public static void WritePrsRecord(BinaryWriter w, PrsRecord rec)
        {
            w.BaseStream.Seek(rec.FileOffset, SeekOrigin.Begin);
            w.Write(rec.DelBit);
            w.Write(rec.ItemPtr);
            w.Write(rec.Qty);
            w.Write(rec.NextPtr);
        }

        public static PrsRecord ReadPrsRecord(BinaryReader r, int offset)
        {
            r.BaseStream.Seek(offset, SeekOrigin.Begin);
            return new PrsRecord
            {
                FileOffset = offset,
                DelBit = r.ReadByte(),
                ItemPtr = r.ReadInt32(),
                Qty = r.ReadInt16(),
                NextPtr = r.ReadInt32()
            };
        }
    }
}