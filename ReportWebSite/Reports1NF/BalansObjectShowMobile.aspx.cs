using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Web.Services;
using System.Web.UI;

// Mobile and desktop versions of the same report. Keep selection, access and disclosure rules in sync
// with Reports1NF/BalansObjectShow.aspx.cs, Reports1NF/BalansObjectShow.aspx and Web.config.
public partial class Reports1NF_BalansObjectShowMobile : Page
{
    private const int PageSize = 25;

    // Public report source and fixed filter values copied from BalansObjectShow.aspx and its Selecting event.
    private const string ReportSource = @"
    FROM view_balans_all vb
    LEFT JOIN reports1nf_balans bal ON vb.balans_id = bal.id
    LEFT JOIN reports1nf_buildings b ON bal.building_1nf_unique_id = b.unique_id
    LEFT OUTER JOIN (
        SELECT obp.org_id, occ.name
        FROM org_by_period obp
        JOIN dict_rent_occupation occ ON occ.id = obp.org_occupation_id
        WHERE obp.period_id = (SELECT TOP 1 id FROM dict_rent_period ORDER BY id DESC)
    ) ddd ON ddd.org_id = vb.organization_id
    WHERE ISNULL(ddd.name, '') NOT IN ('НЕВИЗНАЧЕНІ')
      AND vb.balans_id IN (
          SELECT b.id FROM dbo.reports1nf_balans b
          WHERE b.organization_id = vb.organization_id AND ISNULL(b.is_deleted, 0) = 0
      )
      AND (vb.is_deleted IS NULL OR vb.is_deleted = 0 OR vb.is_not_accepted = 1)
      AND ISNULL(bal.purpose_group_id, 0) <> 31";

    private const string SelectPage = @"
    SELECT vb.balans_id, vb.organization_id, vb.org_full_name, vb.org_zkpo_code,
           vb.district, vb.street_full_name, vb.sqr_total, vb.cost_balans, vb.cost_zalishkova,
           vb.privacynote, vb.object_kind, vb.object_type, vb.[condition], vb.purpose,
           vb.balans_obj_name, vb.modify_date, ISNULL(ddd.name, 'Невідомо') AS sphera_dialnosti
    INTO #MobileBalanceResults" + ReportSource + @"
      AND (@query = N'' OR CHARINDEX(LOWER(@query), LOWER(
          COALESCE(vb.org_full_name, N'') + N' ' + COALESCE(CONVERT(nvarchar(50), vb.org_zkpo_code), N'')
          + N' ' + COALESCE(vb.balans_obj_name, N'') + N' ' + COALESCE(vb.purpose, N''))) > 0)
      AND (@min IS NULL OR vb.sqr_total >= @min)
      AND (@max IS NULL OR vb.sqr_total <= @max)
      AND (@district = N'' OR vb.district = @district)
      AND (@street = N'' OR CHARINDEX(LOWER(@street), LOWER(vb.street_full_name)) > 0);

    SELECT COUNT(*), COALESCE(SUM(sqr_total), 0) FROM #MobileBalanceResults;
    SELECT org_full_name, org_zkpo_code, district, street_full_name, sqr_total, cost_balans,
           cost_zalishkova, privacynote, object_kind, object_type, [condition], purpose,
           balans_obj_name, modify_date, sphera_dialnosti
    FROM #MobileBalanceResults
    ORDER BY balans_id, organization_id, sphera_dialnosti
    OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

    [WebMethod]
    public static object ReadObjects(string query, decimal? min, decimal? max, string district,
        string street, int offset, bool includeOptions)
    {
        if (offset < 0 || min < 0 || max < 0 || min > max)
            throw new ArgumentException("Invalid report filters.");

        var rows = new List<object>();
        var districts = new SortedSet<string>(StringComparer.Create(CultureInfo.GetCultureInfo("uk-UA"), false));
        var streets = new SortedSet<string>(districts.Comparer);
        int total;
        decimal area;
        string connectionString = ConfigurationManager.ConnectionStrings["GUKVConnectionString"].ConnectionString;
        using (var connection = new SqlConnection(connectionString))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SET NOCOUNT ON;" + SelectPage;
            if (includeOptions)
                command.CommandText += "SELECT DISTINCT vb.district, vb.street_full_name" + ReportSource + ";";

            command.Parameters.Add("@query", SqlDbType.NVarChar, 200).Value = (query ?? "").Trim();
            command.Parameters.Add("@district", SqlDbType.NVarChar, 200).Value = (district ?? "").Trim();
            command.Parameters.Add("@street", SqlDbType.NVarChar, 200).Value = (street ?? "").Trim();
            command.Parameters.Add("@min", SqlDbType.Decimal).Value = (object)min ?? DBNull.Value;
            command.Parameters.Add("@max", SqlDbType.Decimal).Value = (object)max ?? DBNull.Value;
            command.Parameters.Add("@offset", SqlDbType.Int).Value = offset;
            command.Parameters.Add("@pageSize", SqlDbType.Int).Value = PageSize;

            connection.Open();
            using (var reader = command.ExecuteReader())
            {
                reader.Read();
                total = reader.GetInt32(0);
                area = Convert.ToDecimal(reader.GetValue(1), CultureInfo.InvariantCulture);
                reader.NextResult();
                while (reader.Read())
                {
                    rows.Add(new
                    {
                        holder = ReadText(reader, "org_full_name"),
                        edrpou = ReadText(reader, "org_zkpo_code"),
                        dist = ReadText(reader, "district"),
                        street = ReadText(reader, "street_full_name"),
                        house = "***",
                        area = ReadNumber(reader, "sqr_total"),
                        cost = ReadNumber(reader, "cost_balans"),
                        rest = ReadNumber(reader, "cost_zalishkova"),
                        reg = ReadText(reader, "privacynote"),
                        kind = ReadText(reader, "object_kind"),
                        type = ReadText(reader, "object_type"),
                        state = ReadText(reader, "condition"),
                        purpose = ReadText(reader, "purpose"),
                        name = ReadText(reader, "balans_obj_name"),
                        date = String.Format(CultureInfo.InvariantCulture, "{0:dd.MM.yyyy HH:mm}", reader["modify_date"]),
                        sphere = ReadText(reader, "sphera_dialnosti")
                    });
                }

                if (includeOptions && reader.NextResult())
                {
                    while (reader.Read())
                    {
                        string districtOption = ReadText(reader, "district");
                        string streetOption = ReadText(reader, "street_full_name");
                        if (districtOption.Length != 0)
                            districts.Add(districtOption);
                        if (streetOption.Length != 0)
                            streets.Add(streetOption);
                    }
                }
            }
        }

        return new { rows, total, area, districts, streets };
    }

    private static string ReadText(SqlDataReader reader, string field)
    {
        return Convert.ToString(reader[field], CultureInfo.InvariantCulture);
    }

    private static decimal? ReadNumber(SqlDataReader reader, string field)
    {
        object value = reader[field];
        return value == DBNull.Value ? (decimal?)null : Convert.ToDecimal(value, CultureInfo.InvariantCulture);
    }
}
