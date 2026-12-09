using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml.Serialization;
using Autodesk.AutoCAD.DatabaseServices;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 结构轴网参数持久化：把轴网参数与轴网整体标识写入实体扩展字典，
    /// 供双击编辑、整体擦除与按轴网快速建模读取。纯数据存取，不依赖界面。
    /// </summary>
    public static class AxisGridStorage
    {
        public const string DictEntryName = "SS_AXIS_GRID_PARAM_V1";

        private const int ChunkSize = 200;

        public static void WriteParams(Transaction tr, DBObject obj, AxisGridParams p, string gridId)
        {
            if (tr == null || obj == null || p == null) return;

            if (obj.ExtensionDictionary.IsNull)
            {
                if (!obj.IsWriteEnabled) obj.UpgradeOpen();
                obj.CreateExtensionDictionary();
            }

            DBDictionary extDict = (DBDictionary)tr.GetObject(obj.ExtensionDictionary, OpenMode.ForWrite);
            Xrecord xrec;
            if (extDict.Contains(DictEntryName))
            {
                xrec = (Xrecord)tr.GetObject(extDict.GetAt(DictEntryName), OpenMode.ForWrite);
            }
            else
            {
                xrec = new Xrecord();
                extDict.SetAt(DictEntryName, xrec);
                tr.AddNewlyCreatedDBObject(xrec, true);
            }

            xrec.Data = BuildBuffer(gridId, p);
        }

        public static bool TryReadParams(DBObject obj, out AxisGridParams parameters, out string gridId)
        {
            parameters = null;
            gridId = string.Empty;
            if (obj == null || obj.ExtensionDictionary.IsNull) return false;

            Database db = obj.Database;
            if (db == null) return false;

            Transaction topTr = db.TransactionManager.TopTransaction;
            if (topTr != null) return ReadFrom(topTr, obj, out parameters, out gridId);

            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                bool ok = ReadFrom(tr, obj, out parameters, out gridId);
                tr.Commit();
                return ok;
            }
        }

        public static bool TryReadGridId(DBObject obj, out string gridId)
        {
            return TryReadParams(obj, out _, out gridId) && !string.IsNullOrWhiteSpace(gridId);
        }

        private static bool ReadFrom(Transaction tr, DBObject obj, out AxisGridParams parameters, out string gridId)
        {
            parameters = null;
            gridId = string.Empty;
            if (tr == null || obj.ExtensionDictionary.IsNull) return false;

            DBDictionary extDict = tr.GetObject(obj.ExtensionDictionary, OpenMode.ForRead) as DBDictionary;
            if (extDict == null || !extDict.Contains(DictEntryName)) return false;

            Xrecord xrec = tr.GetObject(extDict.GetAt(DictEntryName), OpenMode.ForRead) as Xrecord;
            if (xrec == null || xrec.Data == null) return false;

            TypedValue[] values = xrec.Data.AsArray();
            if (values == null || values.Length == 0) return false;

            gridId = values[0].Value as string ?? string.Empty;
            var sb = new StringBuilder();
            for (int i = 1; i < values.Length; i++)
            {
                sb.Append(values[i].Value as string ?? string.Empty);
            }

            parameters = Deserialize(sb.ToString());
            return parameters != null;
        }

        private static ResultBuffer BuildBuffer(string gridId, AxisGridParams p)
        {
            var rb = new ResultBuffer();
            rb.Add(new TypedValue((int)DxfCode.Text, gridId ?? string.Empty));

            string payload = Serialize(p);
            for (int i = 0; i < payload.Length; i += ChunkSize)
            {
                rb.Add(new TypedValue((int)DxfCode.Text,
                    payload.Substring(i, Math.Min(ChunkSize, payload.Length - i))));
            }
            return rb;
        }

        public static string Serialize(AxisGridParams p)
        {
            if (p == null) return string.Empty;
            var serializer = new XmlSerializer(typeof(AxisGridParams));
            using (var sw = new StringWriter(CultureInfo.InvariantCulture))
            {
                serializer.Serialize(sw, p);
                return sw.ToString();
            }
        }

        public static AxisGridParams Deserialize(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload)) return null;
            try
            {
                var serializer = new XmlSerializer(typeof(AxisGridParams));
                using (var sr = new StringReader(payload))
                {
                    return serializer.Deserialize(sr) as AxisGridParams;
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
