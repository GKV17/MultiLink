using System;
using System.IO;
using System.Text;

namespace Core
{

    public enum ComponentType : byte
    {
        Product = 0,   // Изделие
        Node = 1,   // Узел
        Part = 2    // Деталь
    }

    public static class FileConstants
    {
        public const byte SIG0 = (byte)'P';
        public const byte SIG1 = (byte)'S';
        public const int NULL_PTR = -1;

        public const int HDR_SIG = 2;
        public const int HDR_DATALEN = 2;   
        public const int HDR_FIRST_PTR = 4;   
        public const int HDR_FREE_PTR = 4;   
        public const int HDR_PRSNAME = 16;  
        public const int PRD_HEADER_SIZE = HDR_SIG + HDR_DATALEN + HDR_FIRST_PTR + HDR_FREE_PTR + HDR_PRSNAME; // 28

        public const int REC_DEL =  1;   
        public const int REC_SPEC_PTR = 4;  
        public const int REC_NEXT_PTR = 4;   
        public const int PRD_FIXED_PART = REC_DEL + REC_SPEC_PTR + REC_NEXT_PTR;

        public const int PRS_HDR_FIRST = 4;   
        public const int PRS_HDR_FREE = 4;   
        public const int PRS_HEADER_SIZE = PRS_HDR_FIRST + PRS_HDR_FREE; 

        public const int PRS_REC_DEL = 1;  
        public const int PRS_REC_ITEM_PTR = 4;  
        public const int PRS_REC_QTY = 2;  
        public const int PRS_REC_NEXT_PTR = 4;  
        public const int PRS_RECORD_SIZE = PRS_REC_DEL + PRS_REC_ITEM_PTR + PRS_REC_QTY + PRS_REC_NEXT_PTR; // 11
    }

    public class PrdHeader
    {
        public short DataLen { get; set; }
        public int FirstPtr { get; set; } = FileConstants.NULL_PTR;
        public int FreePtr { get; set; }
        public string PrsName { get; set; } = "";

        public int FirstRecordOffset => FileConstants.PRD_HEADER_SIZE;

        public int RecordSize => FileConstants.PRD_FIXED_PART + DataLen;
    }

    public class PrdRecord
    {
        public int FileOffset { get; set; }   
        public byte DelBit { get; set; }   
        public int SpecPtr { get; set; } = FileConstants.NULL_PTR;
        public int NextPtr { get; set; } = FileConstants.NULL_PTR;
        public string Name { get; set; } = "";
        public ComponentType Type { get; set; }

        public bool IsDeleted => DelBit != 0;
    }

    public class PrsHeader
    {
        public int FirstPtr { get; set; } = FileConstants.NULL_PTR;
        public int FreePtr { get; set; }

        public int FirstRecordOffset => FileConstants.PRS_HEADER_SIZE;
    }


    public class PrsRecord
    {
        public int FileOffset { get; set; }
        public byte DelBit { get; set; }
        public int ItemPtr { get; set; } = FileConstants.NULL_PTR;  
        public short Qty { get; set; } = 1;
        public int NextPtr { get; set; } = FileConstants.NULL_PTR;

        public bool IsDeleted => DelBit != 0;
    }
}