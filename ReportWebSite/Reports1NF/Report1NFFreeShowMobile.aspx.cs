using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Web;
using System.Web.Services;
using System.Web.UI;
using ExtDataEntry.Models;

// Mobile and desktop versions of the same report. Keep selection, access and application rules in sync
// with Reports1NF/Report1NFFreeShow.aspx, Reports1NF/Report1NFFreeShow.aspx.cs and Reports1NF/Web.config.
public partial class Reports1NF_Report1NFFreeShowMobile : Page
{
    private const int PageSize = 25;
    private const string ApplicationTokenKey = "Report1NFFreeShowMobile.ApplicationToken";
    private const string EtsAnnouncement = "Розміщено оголошення в ЕТС (для 1 типу)";
    private bool isPhotoRequest;

    private const string ReportSource = @"
    FROM view_reports1nf rep
    JOIN reports1nf_balans bal ON bal.report_id = rep.report_id
    JOIN view_reports1nf_buildings b ON b.unique_id = bal.building_1nf_unique_id
    JOIN dbo.reports1nf_balans_free_square fs ON fs.balans_id = bal.id AND fs.report_id = rep.report_id
    JOIN reports1nf_org_info org ON org.id = bal.organization_id
    LEFT JOIN free_proc_step_dict step ON step.step_id = fs.freecycle_step_dict_id
    WHERE (@rda = 0 OR (rep.org_form_ownership_id IN
        (SELECT id FROM dict_org_ownership WHERE is_rda = 1) AND rep.org_district_id = @rda))
      AND fs.is_included = 1 AND fs.ispriviliger = 0
      AND (@fs_id IS NULL OR fs.id = @fs_id)
      AND (@mode50 = 0 OR fs.freecycle_step_dict_id = 31)
      AND (@lessor = N'' OR dbo.get_reports1NF_orandodatel(b.district, rep.form_of_ownership) = @lessor)";

    private const string StepName = "CASE WHEN step.site_text <> '' THEN step.site_text ELSE step.public_name END";
    private const string ActiveApplication = @"EXISTS (SELECT 1 FROM auction_uchasnik participant
        WHERE participant.free_square_id = fs.id AND participant.UserId = @participantId AND participant.is_arhiv = 0)";
    private const string CanApply = @"CASE WHEN " + CabinetUtils.SecondListPredicate + @"
        OR step.allow_zayav = 0
        OR RTRIM(COALESCE(" + StepName + @", '')) = @ets
        OR COALESCE(dbo.CabinetOrendarStage(fs.id, @userId), '') <> ''
        OR " + ActiveApplication + @"
        THEN 0 ELSE 1 END";

    protected string ApplicationToken
    {
        get
        {
            if (!Request.IsAuthenticated || Utils.NoUseCabinet)
                return "";
            var token = Session[ApplicationTokenKey] as string;
            if (token == null)
            {
                token = Guid.NewGuid().ToString("N");
                Session[ApplicationTokenKey] = token;
            }
            return token;
        }
    }

    protected string AccountUrl
    {
        get { return AccountLink("~/Account/LogoutCabinet.aspx"); }
    }

    protected string LoginUrl
    {
        get { return AccountLink("~/Account/LoginInCabinet.aspx"); }
    }

    protected bool HasCabinet { get { return !Utils.NoUseCabinet; } }

    private string AccountLink(string page)
    {
        return ResolveUrl(page) + "?ReturnUrl=" + HttpUtility.UrlEncode(Request.Url.PathAndQuery);
    }

    private static int? RequestedObject
    {
        get
        {
            string value = HttpContext.Current.Request.QueryString["fs_id"];
            if (String.IsNullOrEmpty(value))
                return null;

            int id;
            if (!Int32.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
                throw new HttpException(400, "Invalid object ID.");
            return id;
        }
    }

    [WebMethod(EnableSession = true)]
    public static object ReadObjects(string query, decimal? min, decimal? max, string district,
        string street, int offset, bool includeOptions)
    {
        if (offset < 0 || min < 0 || max < 0 || min > max)
            throw new ArgumentException("Invalid report filters.");

        const string matchingRows = @"
            SELECT fs.id, b.district, b.street_full_name,
                COALESCE(LTRIM(RTRIM(b.addr_nomer1)) + ' ', '') +
                COALESCE(LTRIM(RTRIM(b.addr_nomer2)) + ' ', '') +
                COALESCE(LTRIM(RTRIM(b.addr_nomer3)), '') AS house,
                org.full_name, org.zkpo_code, org.prozoro_title, fs.floor, fs.total_free_sqr,
                fs.free_sqr_korysna, fs.possible_using, fs.include_in_perelik, fs.prozoro_number,
                CASE WHEN fs.water = 1 THEN 1 WHEN fs.water = 0 THEN 0 END AS water,
                CASE WHEN fs.heating = 1 THEN 1 WHEN fs.heating = 0 THEN 0 END AS heating,
                CASE WHEN fs.power = 1 THEN 1 WHEN fs.power = 0 THEN 0 END AS power,
                CASE WHEN fs.gas = 1 THEN 1 WHEN fs.gas = 0 THEN 0 END AS gas,
                (SELECT q.name FROM dict_1nf_tech_stane q WHERE q.id = fs.free_sqr_condition_id) AS condition,
                (SELECT q.name FROM dict_1nf_power_info q WHERE q.id = fs.power_info_id) AS power_text,
                (SELECT q.name FROM dict_free_object_type q WHERE q.id = fs.free_object_type_id) AS object_type,
                CASE WHEN ISNULL(b.history, 'НІ') = 'НІ' THEN '' ELSE 'ТАК' END AS monument,
                dbo.get_reports1NF_orandodatel(b.district, rep.form_of_ownership) AS lessor,
                CASE WHEN EXISTS (SELECT 1 FROM reports1nf_balans_free_square_photos p WHERE p.free_square_id = fs.id)
                    THEN 1 ELSE 0 END AS has_photo,
                " + StepName + @" AS status_name, " + CanApply + @" AS can_apply,
                CASE WHEN dbo.CabinetOrendarStage(fs.id, @userId) = 'zayavka_podana'
                    OR (dbo.CabinetOrendarStage(fs.id, @userId) = '' AND " + ActiveApplication + @")
                    THEN 1 ELSE 0 END AS applied,
                CASE WHEN step.public_name <> '' THEN 1 ELSE 2 END AS status_order,
                CASE WHEN step.public_name = 'аукціон оголошено' THEN 1 ELSE 2 END AS auction_order
            INTO #MobileFreePremises" + ReportSource + @"
                AND (@query = N'' OR CHARINDEX(LOWER(@query), LOWER(
                    COALESCE(b.street_full_name, N'') + N' ' + COALESCE(org.full_name, N'') + N' ' +
                    COALESCE(CONVERT(nvarchar(50), org.zkpo_code), N'') + N' ' + CONVERT(nvarchar(20), fs.id))) > 0)
                AND (@min IS NULL OR fs.total_free_sqr >= @min)
                AND (@max IS NULL OR fs.total_free_sqr <= @max)
                AND (@district = N'' OR b.district = @district)
                AND (@street = N'' OR CHARINDEX(LOWER(@street), LOWER(b.street_full_name)) > 0);

            SELECT COUNT(*), COALESCE(SUM(total_free_sqr), 0) FROM #MobileFreePremises;
            SELECT * FROM #MobileFreePremises
            ORDER BY status_order, auction_order, full_name, street_full_name, house, total_free_sqr, id
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

        var districts = new SortedSet<string>(StringComparer.Create(CultureInfo.GetCultureInfo("uk-UA"), false));
        var streets = new SortedSet<string>(districts.Comparer);
        var rows = new List<object>();
        bool hasCabinet = !Utils.NoUseCabinet;
        int total;
        decimal area;
        using (var connection = Utils.ConnectToDatabase())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SET NOCOUNT ON;" + matchingRows;
            if (includeOptions)
                command.CommandText += "SELECT DISTINCT b.district, b.street_full_name" + ReportSource + ";";
            AddReportParameters(command);
            AddApplicationParameters(command, Utils.GetUserId());
            command.Parameters.Add("@query", SqlDbType.NVarChar, 200).Value = (query ?? "").Trim();
            command.Parameters.Add("@district", SqlDbType.NVarChar, 200).Value = (district ?? "").Trim();
            command.Parameters.Add("@street", SqlDbType.NVarChar, 200).Value = (street ?? "").Trim();
            command.Parameters.Add("@min", SqlDbType.Decimal).Value = (object)min ?? DBNull.Value;
            command.Parameters.Add("@max", SqlDbType.Decimal).Value = (object)max ?? DBNull.Value;
            command.Parameters.Add("@offset", SqlDbType.Int).Value = offset;
            command.Parameters.Add("@pageSize", SqlDbType.Int).Value = PageSize;

            using (var reader = command.ExecuteReader())
            {
                reader.Read();
                total = reader.GetInt32(0);
                area = Convert.ToDecimal(reader.GetValue(1), CultureInfo.InvariantCulture);
                reader.NextResult();
                while (reader.Read())
                {
                    string power = ReadText(reader, "power_text");
                    rows.Add(new
                    {
                        id = Convert.ToInt32(reader["id"], CultureInfo.InvariantCulture),
                        dist = ReadText(reader, "district"),
                        street = ReadText(reader, "street_full_name"),
                        house = ReadText(reader, "house"),
                        holder = ReadText(reader, "full_name"),
                        edrpou = ReadText(reader, "zkpo_code"),
                        photo = (int)reader["has_photo"] == 1,
                        status = ReadText(reader, "status_name"),
                        list = ReadText(reader, "include_in_perelik"),
                        descr = ReadText(reader, "floor"),
                        total = ReadNumber(reader, "total_free_sqr"),
                        useful = ReadNumber(reader, "free_sqr_korysna"),
                        tech = ReadText(reader, "condition"),
                        use = ReadText(reader, "possible_using"),
                        type = ReadText(reader, "object_type"),
                        monument = ReadText(reader, "monument"),
                        water = UtilityLabel(reader["water"]),
                        heat = UtilityLabel(reader["heating"]),
                        power = power.Length == 0 ? UtilityLabel(reader["power"]) : power,
                        gas = UtilityLabel(reader["gas"]),
                        contact = ReadText(reader, "prozoro_title"),
                        lessor = ReadText(reader, "lessor"),
                        auction = ReadText(reader, "prozoro_number"),
                        canApply = hasCabinet && (int)reader["can_apply"] == 1,
                        applied = hasCabinet && (int)reader["applied"] == 1
                    });
                }

                if (includeOptions && reader.NextResult())
                {
                    while (reader.Read())
                    {
                        string optionDistrict = ReadText(reader, "district");
                        string optionStreet = ReadText(reader, "street_full_name");
                        if (optionDistrict.Length != 0)
                            districts.Add(optionDistrict);
                        if (optionStreet.Length != 0)
                            streets.Add(optionStreet);
                    }
                }
            }
        }

        return new { rows, total, area, districts, streets, selectedId = RequestedObject };
    }

    [WebMethod(EnableSession = true)]
    public static string SubmitApplication(int id, string token)
    {
        HttpContext context = HttpContext.Current;
        string userId = Utils.GetUserId();
        if (!context.Request.IsAuthenticated || String.IsNullOrEmpty(userId))
            return "login";
        if (Utils.NoUseCabinet || String.IsNullOrEmpty(token) ||
            !String.Equals(token, context.Session[ApplicationTokenKey] as string, StringComparison.Ordinal))
            return "unavailable";

        using (var connection = Utils.ConnectToDatabase())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.Parameters.Add("@id", SqlDbType.Int).Value = id;
            command.CommandText = "SELECT id FROM dbo.reports1nf_balans_free_square WITH (UPDLOCK, HOLDLOCK) WHERE id = @id";
            if (command.ExecuteScalar() == null)
                return "unavailable";

            AddReportParameters(command);
            AddApplicationParameters(command, userId);
            command.CommandText = "SELECT TOP (1) " + CanApply + ReportSource + " AND fs.id = @id";
            if (!Object.Equals(command.ExecuteScalar(), 1))
                return "unavailable";

            DateTime submitted = DateTime.Now;
            CabinetUtils.AddUchasnik(id, userId, submitted, connection, transaction);
            CabinetUtils.ChangeStage(id, 200100, connection, transaction);
            CabinetUtils.SendEmail(connection, transaction, id, "Заявка подана -- Орендодавцю", zayavkaDate: submitted);
            CabinetUtils.SendEmail(connection, transaction, id, "Заявка подана -- Орендарю", orendarUserId: userId);
            transaction.Commit();
            return "submitted";
        }
    }

    [WebMethod(EnableSession = true)]
    public static List<int> ReadPhotos(int id)
    {
        return FindPhotos(id, null, null);
    }

    protected void Page_Load(object sender, EventArgs e)
    {
        if (Request.QueryString["mobilePhotoId"] == null)
            return;

        isPhotoRequest = true;
        int id;
        int photoId;
        if (!Int32.TryParse(Request.QueryString["mobileObjectId"], out id) ||
            !Int32.TryParse(Request.QueryString["mobilePhotoId"], out photoId))
        {
            Response.StatusCode = 404;
            return;
        }

        string file = null;
        string contentType = null;
        FindPhotos(id, photoId, (path, type) => { file = path; contentType = type; });
        if (file == null)
        {
            Response.StatusCode = 404;
            return;
        }

        Response.ContentType = contentType;
        Response.AppendHeader("X-Content-Type-Options", "nosniff");
        Response.Cache.SetCacheability(HttpCacheability.Private);
        Response.TransmitFile(file);
    }

    protected override void Render(HtmlTextWriter writer)
    {
        if (!isPhotoRequest)
            base.Render(writer);
    }

    private static List<int> FindPhotos(int id, int? photoId, Action<string, string> selectFile)
    {
        var photos = new List<int>();
        using (var connection = Utils.ConnectToDatabase())
        using (var command = connection.CreateCommand())
        {
            AddReportParameters(command);
            command.Parameters.Add("@id", SqlDbType.Int).Value = id;
            command.Parameters.Add("@photo", SqlDbType.Int).Value = (object)photoId ?? DBNull.Value;
            command.CommandText = @"SELECT p.id, p.file_name, p.file_ext
                FROM reports1nf_balans_free_square_photos p
                WHERE p.free_square_id = @id AND (@photo IS NULL OR p.id = @photo)
                  AND EXISTS (SELECT 1 " + ReportSource + @" AND fs.id = @id)
                ORDER BY p.id";
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    string extension = ReadText(reader, "file_ext");
                    string contentType;
                    switch (extension.ToLowerInvariant())
                    {
                        case ".jpg":
                        case ".jpeg": contentType = "image/jpeg"; break;
                        case ".png": contentType = "image/png"; break;
                        case ".gif": contentType = "image/gif"; break;
                        case ".webp": contentType = "image/webp"; break;
                        case ".bmp": contentType = "image/bmp"; break;
                        default: continue;
                    }

                    string name = ReadText(reader, "file_name") + extension;
                    if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        continue;
                    string folder = Path.Combine(LLLLhotorowUtils.ImgFreeSquareRootFolder, "1nf", id.ToString(CultureInfo.InvariantCulture));
                    string path = Path.Combine(folder, name);
                    if (!File.Exists(path))
                        continue;
                    photos.Add(Convert.ToInt32(reader["id"], CultureInfo.InvariantCulture));
                    if (selectFile != null)
                        selectFile(path, contentType);
                }
            }
        }
        return photos;
    }

    private static void AddReportParameters(SqlCommand command)
    {
        var request = HttpContext.Current.Request;
        command.Parameters.Add("@rda", SqlDbType.Int).Value = Utils.RdaDistrictID;
        command.Parameters.Add("@fs_id", SqlDbType.Int).Value = (object)RequestedObject ?? DBNull.Value;
        command.Parameters.Add("@mode50", SqlDbType.Int).Value = String.IsNullOrEmpty(request.QueryString["mode50"]) ? 0 : 1;
        command.Parameters.Add("@lessor", SqlDbType.NVarChar, 200).Value = DistrictLessor(request.QueryString["district"]);
    }

    private static void AddApplicationParameters(SqlCommand command, string userId)
    {
        Guid participantId;
        command.Parameters.Add("@userId", SqlDbType.NVarChar, 50).Value = userId ?? "";
        command.Parameters.Add("@participantId", SqlDbType.UniqueIdentifier).Value =
            Guid.TryParse(userId, out participantId) ? (object)participantId : DBNull.Value;
        command.Parameters.Add("@ets", SqlDbType.NVarChar, 100).Value = EtsAnnouncement;
    }

    private static string DistrictLessor(string district)
    {
        switch (district)
        {
            case "ПОДІЛЬСЬКИЙ": return "ПОДІЛЬСЬКА РАЙОННА В МІСТІ КИЄВІ ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            case "ПЕЧЕРСЬКИЙ": return "ПЕЧЕРСЬКА РАЙОННА В МІСТІ КИЄВІ ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            case "ДЕСНЯНСЬКИЙ": return "ДЕСНЯНСЬКА РАЙОННА В М.КИЄВІ ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            case "СВЯТОШИНСЬКИЙ": return "СВЯТОШИНСЬКА РАЙОННА В МІСТІ КИЄВІ ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            case "ГОЛОСІЇВСЬКИЙ": return "ГОЛОСІЇВСЬКА РАЙОННА В МІСТІ КИЄВІ ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            case "ОБОЛОНСЬКИЙ": return "ОБОЛОНСЬКА РАЙОННА В М.КИЄВІ ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            case "ДНІПРОВСЬКИЙ": return "ДНІПРОВСЬКА РАЙОННА В МІСТІ КИЄВІ ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            case "СОЛОМ'ЯНСЬКИЙ": return "СОЛОМ'ЯНСЬКА РАЙОННА В МІСТІ КИЄВІ ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            case "ШЕВЧЕНКІВСЬКИЙ": return "ШЕВЧЕНКІВСЬКА РАЙОННА В МІСТІ КИЄВІ  ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            case "ДАРНИЦЬКИЙ": return "ДАРНИЦЬКА РАЙОННА В МІСТІ КИЄВІ ДЕРЖАВНА АДМІНІСТРАЦІЯ";
            default: return "";
        }
    }

    private static string ReadText(SqlDataReader reader, string field)
    {
        return Convert.ToString(reader[field], CultureInfo.InvariantCulture).Trim();
    }

    private static decimal? ReadNumber(SqlDataReader reader, string field)
    {
        object value = reader[field];
        return value == DBNull.Value ? (decimal?)null : Convert.ToDecimal(value, CultureInfo.InvariantCulture);
    }

    private static string UtilityLabel(object value)
    {
        return value == DBNull.Value ? "" : Convert.ToBoolean(value, CultureInfo.InvariantCulture) ? "Так" : "Ні";
    }
}
