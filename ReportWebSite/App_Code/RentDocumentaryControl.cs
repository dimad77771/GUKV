using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Text.RegularExpressions;
using System.Web;
using Syncfusion.DocIO;
using Syncfusion.DocIO.DLS;

public static class RentDocumentaryControl
{
    public static void Download(HttpContext context, int reportId)
    {
        var report = LoadReport(reportId);
        using (var stream = new MemoryStream())
        {
            using (var template = File.OpenRead(context.Server.MapPath("~/Reports1NF/Templates/RentDocumentaryControl.docx")))
                WriteDocument(template, stream, report);

            var response = context.Response;
            response.Clear();
            response.ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
            response.AddHeader("Content-Disposition", "attachment; filename=RentDocumentaryControl-" + reportId + ".docx");
            stream.WriteTo(response.OutputStream);
            response.End();
        }
    }

    private static DataSet LoadReport(int reportId)
    {
        // Resolve the active period once for both the heading and the inspection list.
        const string sql = @"
            DECLARE @period_id int;
            SELECT @period_id = MIN(id) FROM dbo.dict_rent_period WHERE is_active = 1 HAVING COUNT(*) = 1;

            SELECT COALESCE(NULLIF(info.full_name, ''), org.full_name) AS holder_name,
                   info.director_title AS report_contact,
                   DATEPART(QUARTER, p.period_end) AS quarter_number, p.period_year
            FROM dbo.reports1nf r
            LEFT JOIN dbo.reports1nf_org_info info ON info.report_id = r.id
            LEFT JOIN dbo.organizations org ON org.id = r.organization_id
            LEFT JOIN dbo.dict_rent_period p ON p.id = @period_id
            WHERE r.id = @rid;

            SELECT i.arenda_id, i.violations, CONVERT(char(10), i.act_date, 104) AS act_date,
                   i.violation_description, i.measures_taken, i.violation_resolution,
                   COALESCE(NULLIF(i.agreement_num, ''), a.agreement_num) AS agreement_num,
                   holder.full_name AS agreement_holder, tenant.full_name AS tenant_name, tenant.zkpo_code,
                   s.name AS street, b.addr_nomer1, b.addr_nomer2, b.addr_nomer3
            FROM dbo.reports1nf_arenda_inspections i
            JOIN dbo.reports1nf_arenda a ON a.report_id = i.report_id AND a.id = i.arenda_id
            LEFT JOIN dbo.organizations holder ON holder.id = a.org_balans_id
            LEFT JOIN dbo.organizations tenant ON tenant.id = a.org_renter_id
            LEFT JOIN dbo.reports1nf_buildings b ON b.unique_id = a.building_1nf_unique_id
            LEFT JOIN dbo.dict_streets s ON s.id = b.addr_street_id
            WHERE i.report_id = @rid AND i.rent_period_id = @period_id
            ORDER BY i.act_date DESC, i.id DESC";

        var report = new DataSet();
        using (var connection = Utils.ConnectToDatabase())
        using (var cmd = new SqlCommand(sql, connection))
        using (var adapter = new SqlDataAdapter(cmd))
        {
            cmd.Parameters.AddWithValue("@rid", reportId);
            adapter.Fill(report);
        }
        if (report.Tables[0].Rows.Count == 0)
            throw new HttpException(404, "Звіт не знайдено");
        if (report.Tables[0].Rows.Count != 1 || report.Tables[0].Rows[0].IsNull("quarter_number"))
            throw new InvalidOperationException("Не вдалося визначити поточний звітний період.");
        return report;
    }

    private static void WriteDocument(Stream template, Stream output, DataSet report)
    {
        DataRow header = report.Tables[0].Rows[0];
        DataRowCollection inspections = report.Tables[1].Rows;
        string holder = header["holder_name"].ToString();
        string representative = RepresentativeName(header["report_contact"].ToString());
        var agreements = new HashSet<int>();
        var measures = new List<string>();
        int violations = 0;

        using (var doc = new WordDocument(template, FormatType.Docx))
        {
            var marker = doc.Find("{row_holder}", true, false).GetAsOneRange();
            var sample = ((WTableCell)marker.OwnerParagraph.OwnerTextBody).OwnerRow;
            var table = (WTable)sample.Owner;
            foreach (DataRow inspection in inspections)
            {
                agreements.Add((int)inspection["arenda_id"]);
                if (inspection["violations"].ToString().Trim() == "Виявлено")
                    violations++;

                string agreementHolder = inspection["agreement_holder"].ToString().Trim();
                if (agreementHolder.Length == 0)
                    agreementHolder = holder;
                string action = MemoText(inspection["measures_taken"]);
                if (action.Length != 0)
                {
                    string number = inspection["agreement_num"].ToString().Trim().TrimStart('№').TrimStart();
                    string agreement = number.Length == 0 ? "Договір без номера" : "Договір № " + number;
                    if (agreementHolder.Length != 0)
                        agreement += ", " + agreementHolder;
                    measures.Add(agreement + " — " + action);
                }

                WTableRow row = sample.Clone();
                table.Rows.Add(row);
                FillRow(row, inspection, agreementHolder, action);
            }
            table.Rows.Remove(sample);

            doc.Replace("{quarter}", header["quarter_number"].ToString(), true, false);
            doc.Replace("{year}", header["period_year"].ToString(), true, false);
            doc.Replace("{holder_name}", holder, true, false);
            doc.Replace("{agreements_count}", FormatCount(agreements.Count, "договір", "договори", "договорів"), true, false);
            doc.Replace("{violations_count}", FormatCount(violations, "порушення", "порушення", "порушень"), true, false);
            doc.Replace("{holder_rep}", representative, true, false);
            doc.Replace("{measures}", measures.Count == 0 ? "Не зазначено." : string.Join("\v", measures), true, false);
            doc.Save(output, FormatType.Docx);
        }
    }

    private static string RepresentativeName(string contact)
    {
        // Keep the original spacing in a compound surname, even around a dash.
        const string part = @"\p{L}[\p{L}\p{M}'’ʼ]*";
        const string surname = part + @"(?:\s*\p{Pd}\s*" + part + @")*";
        const string givenName = @"(?:\p{L}\.|" + part + @"(?:\p{Pd}" + part + @")*)";
        return Regex.Match(contact.Trim(), "^" + surname + @"(?:\s+" + givenName + @"){0,2}").Value;
    }

    private static string FormatCount(int count, string one, string few, string many)
    {
        int lastTwo = count % 100;
        int last = count % 10;
        string noun = many;
        if (lastTwo < 11 || lastTwo > 14)
        {
            if (last == 1) noun = one;
            else if (last >= 2 && last <= 4) noun = few;
        }
        return count + "\u00a0" + noun;
    }

    private static string MemoText(object value)
    {
        // DocIO represents a line break within a paragraph as a vertical tab.
        return value.ToString().Trim().Replace("\r\n", "\n").Replace('\r', '\n').Replace('\n', '\v');
    }

    private static void FillRow(WTableRow row, DataRow inspection, string agreementHolder, string action)
    {
        string address = RentInspectionAct.FormatBuildingAddress(inspection["street"].ToString(),
            inspection["addr_nomer1"].ToString(), inspection["addr_nomer2"].ToString(), inspection["addr_nomer3"].ToString());
        string tenant = inspection["tenant_name"].ToString().Trim();
        string code = inspection["zkpo_code"].ToString().Trim();
        if (code.Length != 0)
            tenant += (tenant.Length == 0 ? "" : ", ") + "ЄДРПОУ " + code;

        var values = new Dictionary<string, string>
        {
            { "{row_holder}", agreementHolder },
            { "{address}", address },
            { "{agreement_num}", inspection["agreement_num"].ToString() },
            { "{tenant}", tenant },
            { "{act_date}", inspection["act_date"].ToString() },
            { "{description}", MemoText(inspection["violation_description"]) },
            { "{action}", action },
            { "{resolution}", MemoText(inspection["violation_resolution"]) }
        };
        foreach (WTableCell cell in row.Cells)
        {
            var paragraph = (WParagraph)cell.LastParagraph;
            string key = paragraph.Text.Trim();
            paragraph.Replace(key, values[key], true, false);
        }
    }
}
