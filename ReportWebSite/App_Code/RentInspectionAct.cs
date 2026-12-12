using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web;
using Syncfusion.DocIO;
using Syncfusion.DocIO.DLS;

public static class RentInspectionAct
{
    public const string NoViolationsWarning = "Порушень не було";
    public const string ArrearsWarning = "Погасити протягом пяти робочих днів наявну заборгованість у сумі";

    public static void Download(HttpContext context, int reportId, int agreementId, int inspectionId)
    {
        const string sql = @"SELECT i.*, tenant.full_name AS tenant_name, tenant.zkpo_code AS tenant_code,
                giver.full_name AS lessor_name, holder.full_name AS agreement_holder_name,
                street.name AS building_street,
                building.addr_nomer1 AS building_number, building.addr_nomer2 AS building_letters,
                building.addr_nomer3 AS building_block
            FROM dbo.reports1nf_arenda_inspections i
            JOIN dbo.reports1nf_arenda a ON a.report_id=i.report_id AND a.id=i.arenda_id
            LEFT JOIN dbo.organizations tenant ON tenant.id=a.org_renter_id
            LEFT JOIN dbo.organizations giver ON giver.id=a.org_giver_id
            LEFT JOIN dbo.organizations holder ON holder.id=a.org_balans_id
                AND (holder.is_deleted IS NULL OR holder.is_deleted=0)
            LEFT JOIN dbo.reports1nf_buildings building ON building.unique_id=a.building_1nf_unique_id
            LEFT JOIN dbo.dict_streets street ON street.id=building.addr_street_id
            WHERE i.id=@id AND i.report_id=@rid AND i.arenda_id=@aid;

            SELECT purpose_str
            FROM dbo.reports1nf_arenda_decisions
            WHERE report_id=@rid AND arenda_id=@aid AND purpose_str IS NOT NULL
            ORDER BY id";
        var values = new Dictionary<string, string>();
        var culture = CultureInfo.GetCultureInfo("uk-UA");
        using (var connection = Utils.ConnectToDatabase())
        using (var cmd = new SqlCommand(sql, connection))
        {
            cmd.Parameters.AddWithValue("@id", inspectionId);
            cmd.Parameters.AddWithValue("@rid", reportId);
            cmd.Parameters.AddWithValue("@aid", agreementId);
            using (var row = cmd.ExecuteReader())
            {
                if (!row.Read()) throw new HttpException(404, "Перевірку не знайдено");
                for (int i = 0; i < row.FieldCount; i++)
                {
                    object value = row.GetValue(i);
                    values[row.GetName(i)] = value is DateTime
                        ? ((DateTime)value).ToString("dd.MM.yyyy")
                        : Convert.ToString(value, culture);
                }

                var purposes = new SortedSet<string>(StringComparer.Create(culture, true));
                row.NextResult();
                while (row.Read())
                {
                    string purpose = row.GetString(0).Trim();
                    if (purpose.Length > 0)
                        purposes.Add(purpose);
                }
                values["property_use"] = string.Join(", ", purposes);
            }
        }

        values["holder_name"] = values["agreement_holder_name"];
        values["building_address"] = FormatBuildingAddress(
            values["building_street"], values["building_number"], values["building_letters"], values["building_block"]);

        string arrearsTotal;
        decimal arrearsAmount;
        values["rent_arrears_suffix"] = values["warning"] == ArrearsWarning
            && values.TryGetValue("rent_arrears_total", out arrearsTotal)
            && decimal.TryParse(arrearsTotal, NumberStyles.Number, culture, out arrearsAmount)
            ? " " + arrearsAmount.ToString("N2", culture) + " грн. (без ПДВ)"
            : string.Empty;

        using (var stream = new MemoryStream())
        {
            using (var template = File.OpenRead(context.Server.MapPath("~/Reports1NF/Templates/RentInspectionAct.docx")))
            using (var doc = new WordDocument(template, FormatType.Docx))
            {
                foreach (var field in values)
                {
                    // DocIO uses a vertical tab for a line break within a paragraph.
                    string value = (field.Value ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Replace('\n', '\v');
                    doc.Replace("{" + field.Key + "}", value, true, false);
                }
                doc.Save(stream, FormatType.Docx);
            }
            var response = context.Response;
            response.Clear();
            response.ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
            response.AddHeader("Content-Disposition", "attachment; filename=RentInspection-" + inspectionId + ".docx");
            stream.WriteTo(response.OutputStream);
            response.End();
        }
    }

    internal static string FormatBuildingAddress(string street, string number, string letters, string block)
    {
        string house = string.Join(" ", new[] { number.Trim(), letters.Trim() }.Where(part => part.Length > 0));
        block = block.Trim();
        string blockPart = block.Length > 0 ? "корп. " + block : string.Empty;
        return string.Join(", ", new[] { street.Trim(), house, blockPart }.Where(part => part.Length > 0));
    }
}
