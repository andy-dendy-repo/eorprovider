using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace EorProvider.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddCountries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Countries",
                columns: table => new
                {
                    Code = table.Column<string>(type: "TEXT", maxLength: 2, nullable: false),
                    Alpha3 = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Slug = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Region = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Countries", x => x.Code);
                });

            migrationBuilder.InsertData(
                table: "Countries",
                columns: new[] { "Code", "Alpha3", "Name", "Region", "Slug" },
                values: new object[,]
                {
                    { "AD", "AND", "Andorra", "Europe", "andorra" },
                    { "AE", "ARE", "United Arab Emirates", "Asia", "united-arab-emirates" },
                    { "AF", "AFG", "Afghanistan", "Asia", "afghanistan" },
                    { "AG", "ATG", "Antigua & Barbuda", "Americas", "antigua-barbuda" },
                    { "AI", "AIA", "Anguilla", "Americas", "anguilla" },
                    { "AL", "ALB", "Albania", "Europe", "albania" },
                    { "AM", "ARM", "Armenia", "Asia", "armenia" },
                    { "AO", "AGO", "Angola", "Africa", "angola" },
                    { "AQ", "ATA", "Antarctica", "Antarctica", "antarctica" },
                    { "AR", "ARG", "Argentina", "Americas", "argentina" },
                    { "AS", "ASM", "American Samoa", "Oceania", "american-samoa" },
                    { "AT", "AUT", "Austria", "Europe", "austria" },
                    { "AU", "AUS", "Australia", "Oceania", "australia" },
                    { "AW", "ABW", "Aruba", "Americas", "aruba" },
                    { "AX", "ALA", "Åland Islands", "Europe", "aland-islands" },
                    { "AZ", "AZE", "Azerbaijan", "Asia", "azerbaijan" },
                    { "BA", "BIH", "Bosnia & Herzegovina", "Europe", "bosnia-herzegovina" },
                    { "BB", "BRB", "Barbados", "Americas", "barbados" },
                    { "BD", "BGD", "Bangladesh", "Asia", "bangladesh" },
                    { "BE", "BEL", "Belgium", "Europe", "belgium" },
                    { "BF", "BFA", "Burkina Faso", "Africa", "burkina-faso" },
                    { "BG", "BGR", "Bulgaria", "Europe", "bulgaria" },
                    { "BH", "BHR", "Bahrain", "Asia", "bahrain" },
                    { "BI", "BDI", "Burundi", "Africa", "burundi" },
                    { "BJ", "BEN", "Benin", "Africa", "benin" },
                    { "BL", "BLM", "St. Barthélemy", "Americas", "st-barthelemy" },
                    { "BM", "BMU", "Bermuda", "Americas", "bermuda" },
                    { "BN", "BRN", "Brunei", "Asia", "brunei" },
                    { "BO", "BOL", "Bolivia", "Americas", "bolivia" },
                    { "BQ", "BES", "Caribbean Netherlands", "Americas", "caribbean-netherlands" },
                    { "BR", "BRA", "Brazil", "Americas", "brazil" },
                    { "BS", "BHS", "Bahamas", "Americas", "bahamas" },
                    { "BT", "BTN", "Bhutan", "Asia", "bhutan" },
                    { "BV", "BVT", "Bouvet Island", "Americas", "bouvet-island" },
                    { "BW", "BWA", "Botswana", "Africa", "botswana" },
                    { "BY", "BLR", "Belarus", "Europe", "belarus" },
                    { "BZ", "BLZ", "Belize", "Americas", "belize" },
                    { "CA", "CAN", "Canada", "Americas", "canada" },
                    { "CC", "CCK", "Cocos (Keeling) Islands", "Oceania", "cocos-keeling-islands" },
                    { "CD", "COD", "Congo - Kinshasa", "Africa", "congo-kinshasa" },
                    { "CF", "CAF", "Central African Republic", "Africa", "central-african-republic" },
                    { "CG", "COG", "Congo - Brazzaville", "Africa", "congo-brazzaville" },
                    { "CH", "CHE", "Switzerland", "Europe", "switzerland" },
                    { "CI", "CIV", "Côte d’Ivoire", "Africa", "cote-divoire" },
                    { "CK", "COK", "Cook Islands", "Oceania", "cook-islands" },
                    { "CL", "CHL", "Chile", "Americas", "chile" },
                    { "CM", "CMR", "Cameroon", "Africa", "cameroon" },
                    { "CN", "CHN", "China", "Asia", "china" },
                    { "CO", "COL", "Colombia", "Americas", "colombia" },
                    { "CR", "CRI", "Costa Rica", "Americas", "costa-rica" },
                    { "CU", "CUB", "Cuba", "Americas", "cuba" },
                    { "CV", "CPV", "Cape Verde", "Africa", "cape-verde" },
                    { "CW", "CUW", "Curaçao", "Americas", "curacao" },
                    { "CX", "CXR", "Christmas Island", "Oceania", "christmas-island" },
                    { "CY", "CYP", "Cyprus", "Asia", "cyprus" },
                    { "CZ", "CZE", "Czechia", "Europe", "czechia" },
                    { "DE", "DEU", "Germany", "Europe", "germany" },
                    { "DJ", "DJI", "Djibouti", "Africa", "djibouti" },
                    { "DK", "DNK", "Denmark", "Europe", "denmark" },
                    { "DM", "DMA", "Dominica", "Americas", "dominica" },
                    { "DO", "DOM", "Dominican Republic", "Americas", "dominican-republic" },
                    { "DZ", "DZA", "Algeria", "Africa", "algeria" },
                    { "EC", "ECU", "Ecuador", "Americas", "ecuador" },
                    { "EE", "EST", "Estonia", "Europe", "estonia" },
                    { "EG", "EGY", "Egypt", "Africa", "egypt" },
                    { "EH", "ESH", "Western Sahara", "Africa", "western-sahara" },
                    { "ER", "ERI", "Eritrea", "Africa", "eritrea" },
                    { "ES", "ESP", "Spain", "Europe", "spain" },
                    { "ET", "ETH", "Ethiopia", "Africa", "ethiopia" },
                    { "FI", "FIN", "Finland", "Europe", "finland" },
                    { "FJ", "FJI", "Fiji", "Oceania", "fiji" },
                    { "FK", "FLK", "Falkland Islands", "Americas", "falkland-islands" },
                    { "FM", "FSM", "Micronesia", "Oceania", "micronesia" },
                    { "FO", "FRO", "Faroe Islands", "Europe", "faroe-islands" },
                    { "FR", "FRA", "France", "Europe", "france" },
                    { "GA", "GAB", "Gabon", "Africa", "gabon" },
                    { "GB", "GBR", "United Kingdom", "Europe", "united-kingdom" },
                    { "GD", "GRD", "Grenada", "Americas", "grenada" },
                    { "GE", "GEO", "Georgia", "Asia", "georgia" },
                    { "GF", "GUF", "French Guiana", "Americas", "french-guiana" },
                    { "GG", "GGY", "Guernsey", "Europe", "guernsey" },
                    { "GH", "GHA", "Ghana", "Africa", "ghana" },
                    { "GI", "GIB", "Gibraltar", "Europe", "gibraltar" },
                    { "GL", "GRL", "Greenland", "Americas", "greenland" },
                    { "GM", "GMB", "Gambia", "Africa", "gambia" },
                    { "GN", "GIN", "Guinea", "Africa", "guinea" },
                    { "GP", "GLP", "Guadeloupe", "Americas", "guadeloupe" },
                    { "GQ", "GNQ", "Equatorial Guinea", "Africa", "equatorial-guinea" },
                    { "GR", "GRC", "Greece", "Europe", "greece" },
                    { "GS", "SGS", "South Georgia & South Sandwich Islands", "Americas", "south-georgia-south-sandwich-islands" },
                    { "GT", "GTM", "Guatemala", "Americas", "guatemala" },
                    { "GU", "GUM", "Guam", "Oceania", "guam" },
                    { "GW", "GNB", "Guinea-Bissau", "Africa", "guinea-bissau" },
                    { "GY", "GUY", "Guyana", "Americas", "guyana" },
                    { "HK", "HKG", "Hong Kong SAR China", "Asia", "hong-kong-sar-china" },
                    { "HM", "HMD", "Heard & McDonald Islands", "Oceania", "heard-mcdonald-islands" },
                    { "HN", "HND", "Honduras", "Americas", "honduras" },
                    { "HR", "HRV", "Croatia", "Europe", "croatia" },
                    { "HT", "HTI", "Haiti", "Americas", "haiti" },
                    { "HU", "HUN", "Hungary", "Europe", "hungary" },
                    { "ID", "IDN", "Indonesia", "Asia", "indonesia" },
                    { "IE", "IRL", "Ireland", "Europe", "ireland" },
                    { "IL", "ISR", "Israel", "Asia", "israel" },
                    { "IM", "IMN", "Isle of Man", "Europe", "isle-of-man" },
                    { "IN", "IND", "India", "Asia", "india" },
                    { "IO", "IOT", "British Indian Ocean Territory", "Africa", "british-indian-ocean-territory" },
                    { "IQ", "IRQ", "Iraq", "Asia", "iraq" },
                    { "IR", "IRN", "Iran", "Asia", "iran" },
                    { "IS", "ISL", "Iceland", "Europe", "iceland" },
                    { "IT", "ITA", "Italy", "Europe", "italy" },
                    { "JE", "JEY", "Jersey", "Europe", "jersey" },
                    { "JM", "JAM", "Jamaica", "Americas", "jamaica" },
                    { "JO", "JOR", "Jordan", "Asia", "jordan" },
                    { "JP", "JPN", "Japan", "Asia", "japan" },
                    { "KE", "KEN", "Kenya", "Africa", "kenya" },
                    { "KG", "KGZ", "Kyrgyzstan", "Asia", "kyrgyzstan" },
                    { "KH", "KHM", "Cambodia", "Asia", "cambodia" },
                    { "KI", "KIR", "Kiribati", "Oceania", "kiribati" },
                    { "KM", "COM", "Comoros", "Africa", "comoros" },
                    { "KN", "KNA", "St. Kitts & Nevis", "Americas", "st-kitts-nevis" },
                    { "KP", "PRK", "North Korea", "Asia", "north-korea" },
                    { "KR", "KOR", "South Korea", "Asia", "south-korea" },
                    { "KW", "KWT", "Kuwait", "Asia", "kuwait" },
                    { "KY", "CYM", "Cayman Islands", "Americas", "cayman-islands" },
                    { "KZ", "KAZ", "Kazakhstan", "Asia", "kazakhstan" },
                    { "LA", "LAO", "Laos", "Asia", "laos" },
                    { "LB", "LBN", "Lebanon", "Asia", "lebanon" },
                    { "LC", "LCA", "St. Lucia", "Americas", "st-lucia" },
                    { "LI", "LIE", "Liechtenstein", "Europe", "liechtenstein" },
                    { "LK", "LKA", "Sri Lanka", "Asia", "sri-lanka" },
                    { "LR", "LBR", "Liberia", "Africa", "liberia" },
                    { "LS", "LSO", "Lesotho", "Africa", "lesotho" },
                    { "LT", "LTU", "Lithuania", "Europe", "lithuania" },
                    { "LU", "LUX", "Luxembourg", "Europe", "luxembourg" },
                    { "LV", "LVA", "Latvia", "Europe", "latvia" },
                    { "LY", "LBY", "Libya", "Africa", "libya" },
                    { "MA", "MAR", "Morocco", "Africa", "morocco" },
                    { "MC", "MCO", "Monaco", "Europe", "monaco" },
                    { "MD", "MDA", "Moldova", "Europe", "moldova" },
                    { "ME", "MNE", "Montenegro", "Europe", "montenegro" },
                    { "MF", "MAF", "St. Martin", "Americas", "st-martin" },
                    { "MG", "MDG", "Madagascar", "Africa", "madagascar" },
                    { "MH", "MHL", "Marshall Islands", "Oceania", "marshall-islands" },
                    { "MK", "MKD", "North Macedonia", "Europe", "north-macedonia" },
                    { "ML", "MLI", "Mali", "Africa", "mali" },
                    { "MM", "MMR", "Myanmar (Burma)", "Asia", "myanmar-burma" },
                    { "MN", "MNG", "Mongolia", "Asia", "mongolia" },
                    { "MO", "MAC", "Macao SAR China", "Asia", "macao-sar-china" },
                    { "MP", "MNP", "Northern Mariana Islands", "Oceania", "northern-mariana-islands" },
                    { "MQ", "MTQ", "Martinique", "Americas", "martinique" },
                    { "MR", "MRT", "Mauritania", "Africa", "mauritania" },
                    { "MS", "MSR", "Montserrat", "Americas", "montserrat" },
                    { "MT", "MLT", "Malta", "Europe", "malta" },
                    { "MU", "MUS", "Mauritius", "Africa", "mauritius" },
                    { "MV", "MDV", "Maldives", "Asia", "maldives" },
                    { "MW", "MWI", "Malawi", "Africa", "malawi" },
                    { "MX", "MEX", "Mexico", "Americas", "mexico" },
                    { "MY", "MYS", "Malaysia", "Asia", "malaysia" },
                    { "MZ", "MOZ", "Mozambique", "Africa", "mozambique" },
                    { "NA", "NAM", "Namibia", "Africa", "namibia" },
                    { "NC", "NCL", "New Caledonia", "Oceania", "new-caledonia" },
                    { "NE", "NER", "Niger", "Africa", "niger" },
                    { "NF", "NFK", "Norfolk Island", "Oceania", "norfolk-island" },
                    { "NG", "NGA", "Nigeria", "Africa", "nigeria" },
                    { "NI", "NIC", "Nicaragua", "Americas", "nicaragua" },
                    { "NL", "NLD", "Netherlands", "Europe", "netherlands" },
                    { "NO", "NOR", "Norway", "Europe", "norway" },
                    { "NP", "NPL", "Nepal", "Asia", "nepal" },
                    { "NR", "NRU", "Nauru", "Oceania", "nauru" },
                    { "NU", "NIU", "Niue", "Oceania", "niue" },
                    { "NZ", "NZL", "New Zealand", "Oceania", "new-zealand" },
                    { "OM", "OMN", "Oman", "Asia", "oman" },
                    { "PA", "PAN", "Panama", "Americas", "panama" },
                    { "PE", "PER", "Peru", "Americas", "peru" },
                    { "PF", "PYF", "French Polynesia", "Oceania", "french-polynesia" },
                    { "PG", "PNG", "Papua New Guinea", "Oceania", "papua-new-guinea" },
                    { "PH", "PHL", "Philippines", "Asia", "philippines" },
                    { "PK", "PAK", "Pakistan", "Asia", "pakistan" },
                    { "PL", "POL", "Poland", "Europe", "poland" },
                    { "PM", "SPM", "St. Pierre & Miquelon", "Americas", "st-pierre-miquelon" },
                    { "PN", "PCN", "Pitcairn Islands", "Oceania", "pitcairn-islands" },
                    { "PR", "PRI", "Puerto Rico", "Americas", "puerto-rico" },
                    { "PS", "PSE", "Palestinian Territories", "Asia", "palestinian-territories" },
                    { "PT", "PRT", "Portugal", "Europe", "portugal" },
                    { "PW", "PLW", "Palau", "Oceania", "palau" },
                    { "PY", "PRY", "Paraguay", "Americas", "paraguay" },
                    { "QA", "QAT", "Qatar", "Asia", "qatar" },
                    { "RE", "REU", "Réunion", "Africa", "reunion" },
                    { "RO", "ROU", "Romania", "Europe", "romania" },
                    { "RS", "SRB", "Serbia", "Europe", "serbia" },
                    { "RU", "RUS", "Russia", "Europe", "russia" },
                    { "RW", "RWA", "Rwanda", "Africa", "rwanda" },
                    { "SA", "SAU", "Saudi Arabia", "Asia", "saudi-arabia" },
                    { "SB", "SLB", "Solomon Islands", "Oceania", "solomon-islands" },
                    { "SC", "SYC", "Seychelles", "Africa", "seychelles" },
                    { "SD", "SDN", "Sudan", "Africa", "sudan" },
                    { "SE", "SWE", "Sweden", "Europe", "sweden" },
                    { "SG", "SGP", "Singapore", "Asia", "singapore" },
                    { "SH", "SHN", "St. Helena", "Africa", "st-helena" },
                    { "SI", "SVN", "Slovenia", "Europe", "slovenia" },
                    { "SJ", "SJM", "Svalbard & Jan Mayen", "Europe", "svalbard-jan-mayen" },
                    { "SK", "SVK", "Slovakia", "Europe", "slovakia" },
                    { "SL", "SLE", "Sierra Leone", "Africa", "sierra-leone" },
                    { "SM", "SMR", "San Marino", "Europe", "san-marino" },
                    { "SN", "SEN", "Senegal", "Africa", "senegal" },
                    { "SO", "SOM", "Somalia", "Africa", "somalia" },
                    { "SR", "SUR", "Suriname", "Americas", "suriname" },
                    { "SS", "SSD", "South Sudan", "Africa", "south-sudan" },
                    { "ST", "STP", "São Tomé & Príncipe", "Africa", "sao-tome-principe" },
                    { "SV", "SLV", "El Salvador", "Americas", "el-salvador" },
                    { "SX", "SXM", "Sint Maarten", "Americas", "sint-maarten" },
                    { "SY", "SYR", "Syria", "Asia", "syria" },
                    { "SZ", "SWZ", "Eswatini", "Africa", "eswatini" },
                    { "TC", "TCA", "Turks & Caicos Islands", "Americas", "turks-caicos-islands" },
                    { "TD", "TCD", "Chad", "Africa", "chad" },
                    { "TF", "ATF", "French Southern Territories", "Africa", "french-southern-territories" },
                    { "TG", "TGO", "Togo", "Africa", "togo" },
                    { "TH", "THA", "Thailand", "Asia", "thailand" },
                    { "TJ", "TJK", "Tajikistan", "Asia", "tajikistan" },
                    { "TK", "TKL", "Tokelau", "Oceania", "tokelau" },
                    { "TL", "TLS", "Timor-Leste", "Asia", "timor-leste" },
                    { "TM", "TKM", "Turkmenistan", "Asia", "turkmenistan" },
                    { "TN", "TUN", "Tunisia", "Africa", "tunisia" },
                    { "TO", "TON", "Tonga", "Oceania", "tonga" },
                    { "TR", "TUR", "Türkiye", "Asia", "turkiye" },
                    { "TT", "TTO", "Trinidad & Tobago", "Americas", "trinidad-tobago" },
                    { "TV", "TUV", "Tuvalu", "Oceania", "tuvalu" },
                    { "TW", "TWN", "Taiwan", "Antarctica", "taiwan" },
                    { "TZ", "TZA", "Tanzania", "Africa", "tanzania" },
                    { "UA", "UKR", "Ukraine", "Europe", "ukraine" },
                    { "UG", "UGA", "Uganda", "Africa", "uganda" },
                    { "UM", "UMI", "U.S. Outlying Islands", "Oceania", "u-s-outlying-islands" },
                    { "US", "USA", "United States", "Americas", "united-states" },
                    { "UY", "URY", "Uruguay", "Americas", "uruguay" },
                    { "UZ", "UZB", "Uzbekistan", "Asia", "uzbekistan" },
                    { "VA", "VAT", "Vatican City", "Europe", "vatican-city" },
                    { "VC", "VCT", "St. Vincent & Grenadines", "Americas", "st-vincent-grenadines" },
                    { "VE", "VEN", "Venezuela", "Americas", "venezuela" },
                    { "VG", "VGB", "British Virgin Islands", "Americas", "british-virgin-islands" },
                    { "VI", "VIR", "U.S. Virgin Islands", "Americas", "u-s-virgin-islands" },
                    { "VN", "VNM", "Vietnam", "Asia", "vietnam" },
                    { "VU", "VUT", "Vanuatu", "Oceania", "vanuatu" },
                    { "WF", "WLF", "Wallis & Futuna", "Oceania", "wallis-futuna" },
                    { "WS", "WSM", "Samoa", "Oceania", "samoa" },
                    { "XK", "XKX", "Kosovo", "Europe", "kosovo" },
                    { "YE", "YEM", "Yemen", "Asia", "yemen" },
                    { "YT", "MYT", "Mayotte", "Africa", "mayotte" },
                    { "ZA", "ZAF", "South Africa", "Africa", "south-africa" },
                    { "ZM", "ZMB", "Zambia", "Africa", "zambia" },
                    { "ZW", "ZWE", "Zimbabwe", "Africa", "zimbabwe" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Providers_HeadquartersCountry",
                table: "Providers",
                column: "HeadquartersCountry");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderPrices_CountryCode",
                table: "ProviderPrices",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderCountries_CountryCode",
                table: "ProviderCountries",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_Countries_Alpha3",
                table: "Countries",
                column: "Alpha3",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Countries_Slug",
                table: "Countries",
                column: "Slug",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ProviderCountries_Countries_CountryCode",
                table: "ProviderCountries",
                column: "CountryCode",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProviderPrices_Countries_CountryCode",
                table: "ProviderPrices",
                column: "CountryCode",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Providers_Countries_HeadquartersCountry",
                table: "Providers",
                column: "HeadquartersCountry",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProviderCountries_Countries_CountryCode",
                table: "ProviderCountries");

            migrationBuilder.DropForeignKey(
                name: "FK_ProviderPrices_Countries_CountryCode",
                table: "ProviderPrices");

            migrationBuilder.DropForeignKey(
                name: "FK_Providers_Countries_HeadquartersCountry",
                table: "Providers");

            migrationBuilder.DropTable(
                name: "Countries");

            migrationBuilder.DropIndex(
                name: "IX_Providers_HeadquartersCountry",
                table: "Providers");

            migrationBuilder.DropIndex(
                name: "IX_ProviderPrices_CountryCode",
                table: "ProviderPrices");

            migrationBuilder.DropIndex(
                name: "IX_ProviderCountries_CountryCode",
                table: "ProviderCountries");
        }
    }
}
