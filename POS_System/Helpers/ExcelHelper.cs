using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace POS_System.Helpers
{
    // Writes a simple .xlsx file without any extra package.
    // Text stays text, so 012345678 keeps its first zero and "=1+1" is never run as a formula.
    public static class ExcelHelper
    {
        private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string Package = "http://schemas.openxmlformats.org/package/2006/";

        public static byte[] Create<T>(IEnumerable<T> rows, params (string Title, Func<T, object?> Value)[] columns)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                Add(zip, "[Content_Types].xml", $"<Types xmlns=\"{Package}content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
                Add(zip, "_rels/.rels", $"<Relationships xmlns=\"{Package}relationships\"><Relationship Id=\"rId1\" Type=\"{Rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                Add(zip, "xl/workbook.xml", $"<workbook xmlns=\"{Main}\" xmlns:r=\"{Rel}\"><sheets><sheet name=\"List\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                Add(zip, "xl/_rels/workbook.xml.rels", $"<Relationships xmlns=\"{Package}relationships\"><Relationship Id=\"rId1\" Type=\"{Rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"{Rel}/styles\" Target=\"styles.xml\"/></Relationships>");
                // Style 1 = bold, for the first row
                Add(zip, "xl/styles.xml", $"<styleSheet xmlns=\"{Main}\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"2\"><xf xfId=\"0\"/><xf xfId=\"0\" fontId=\"1\" applyFont=\"1\"/></cellXfs></styleSheet>");

                using var xml = XmlWriter.Create(zip.CreateEntry("xl/worksheets/sheet1.xml").Open(), new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = true });
                xml.WriteStartElement("worksheet", Main);
                xml.WriteStartElement("cols", Main);
                xml.WriteStartElement("col", Main);
                xml.WriteAttributeString("min", "1");
                xml.WriteAttributeString("max", columns.Length.ToString());
                xml.WriteAttributeString("width", "20");
                xml.WriteAttributeString("customWidth", "1");
                xml.WriteEndElement();
                xml.WriteEndElement();
                xml.WriteStartElement("sheetData", Main);
                Row(xml, columns.Select(c => (object?)c.Title), true);
                foreach (var row in rows) Row(xml, columns.Select(c => c.Value(row)), false);
                xml.WriteEndElement();
                xml.WriteEndElement();
            }
            return stream.ToArray();
        }

        private static void Row(XmlWriter xml, IEnumerable<object?> values, bool bold)
        {
            xml.WriteStartElement("row", Main);
            foreach (var value in values)
            {
                xml.WriteStartElement("c", Main);
                if (bold) xml.WriteAttributeString("s", "1");
                if (value is int or decimal)
                {
                    xml.WriteElementString("v", Main, Convert.ToString(value, CultureInfo.InvariantCulture));
                }
                else if (value != null)
                {
                    var text = value is DateTime date ? date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : value.ToString()!;
                    xml.WriteAttributeString("t", "inlineStr");
                    xml.WriteStartElement("is", Main);
                    xml.WriteStartElement("t", Main);
                    xml.WriteAttributeString("xml", "space", null, "preserve");
                    // Letters that are not allowed in a file (for example from a barcode scanner)
                    xml.WriteString(new string(text.Where(c => c >= ' ' && c < '\uFFFE' || c is '\n' or '\t').ToArray()));
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }

        private static void Add(ZipArchive zip, string name, string content)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
            writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + content);
        }
    }
}
