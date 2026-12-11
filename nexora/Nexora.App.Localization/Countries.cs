using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Nexora.Core.Configuration;

namespace Nexora.App.Localization;

public static class Countries
{
	private static readonly Dictionary<string, (string English, string Persian)> Names = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
	{
		["ad"] = ("Andorra", "آندورا"),
		["ae"] = ("United Arab Emirates", "امارات"),
		["af"] = ("Afghanistan", "افغانستان"),
		["ag"] = ("Antigua and Barbuda", "آنتیگوا و باربودا"),
		["ai"] = ("Anguilla", "آنگویلا"),
		["al"] = ("Albania", "آلبانی"),
		["am"] = ("Armenia", "ارمنستان"),
		["ao"] = ("Angola", "آنگولا"),
		["aq"] = ("Antarctica", "جنوبگان"),
		["ar"] = ("Argentina", "آرژانتین"),
		["as"] = ("American Samoa", "ساموآی آمریکا"),
		["at"] = ("Austria", "اتریش"),
		["au"] = ("Australia", "استرالیا"),
		["aw"] = ("Aruba", "آروبا"),
		["ax"] = ("Åland Islands", "جزایر آلاند"),
		["az"] = ("Azerbaijan", "آذربایجان"),
		["ba"] = ("Bosnia and Herzegovina", "بوسنی و هرزگوین"),
		["bb"] = ("Barbados", "باربادوس"),
		["bd"] = ("Bangladesh", "بنگلادش"),
		["be"] = ("Belgium", "بلژیک"),
		["bf"] = ("Burkina Faso", "بورکینافاسو"),
		["bg"] = ("Bulgaria", "بلغارستان"),
		["bh"] = ("Bahrain", "بحرین"),
		["bi"] = ("Burundi", "بوروندی"),
		["bj"] = ("Benin", "بنین"),
		["bl"] = ("Saint Barthélemy", "سن بارتلمی"),
		["bm"] = ("Bermuda", "برمودا"),
		["bn"] = ("Brunei", "برونئی"),
		["bo"] = ("Bolivia", "بولیوی"),
		["bq"] = ("Caribbean Netherlands", "جزایر کارائیب هلند"),
		["br"] = ("Brazil", "برزیل"),
		["bs"] = ("Bahamas", "باهاما"),
		["bt"] = ("Bhutan", "بوتان"),
		["bv"] = ("Bouvet Island", "جزیره بووه"),
		["bw"] = ("Botswana", "بوتسوانا"),
		["by"] = ("Belarus", "بلاروس"),
		["bz"] = ("Belize", "بلیز"),
		["ca"] = ("Canada", "کانادا"),
		["cc"] = ("Cocos (Keeling) Islands", "جزایر کوکوس"),
		["cd"] = ("DR Congo", "کنگو کینشاسا"),
		["cf"] = ("Central African Republic", "جمهوری آفریقای مرکزی"),
		["cg"] = ("Republic of the Congo", "کنگو برازاویل"),
		["ch"] = ("Switzerland", "سوئیس"),
		["ci"] = ("Côte d'Ivoire (Ivory Coast)", "ساحل عاج"),
		["ck"] = ("Cook Islands", "جزایر کوک"),
		["cl"] = ("Chile", "شیلی"),
		["cm"] = ("Cameroon", "کامرون"),
		["cn"] = ("China", "چین"),
		["co"] = ("Colombia", "کلمبیا"),
		["cr"] = ("Costa Rica", "کاستاریکا"),
		["cu"] = ("Cuba", "کوبا"),
		["cv"] = ("Cape Verde", "کیپ ورد"),
		["cw"] = ("Curaçao", "کوراسائو"),
		["cx"] = ("Christmas Island", "جزیره کریسمس"),
		["cy"] = ("Cyprus", "قبرس"),
		["cz"] = ("Czechia", "چک"),
		["de"] = ("Germany", "آلمان"),
		["dj"] = ("Djibouti", "جیبوتی"),
		["dk"] = ("Denmark", "دانمارک"),
		["dm"] = ("Dominica", "دومینیکا"),
		["do"] = ("Dominican Republic", "جمهوری دومینیکن"),
		["dz"] = ("Algeria", "الجزایر"),
		["ec"] = ("Ecuador", "اکوادور"),
		["ee"] = ("Estonia", "استونی"),
		["eg"] = ("Egypt", "مصر"),
		["eh"] = ("Western Sahara", "صحرای غربی"),
		["er"] = ("Eritrea", "اریتره"),
		["es"] = ("Spain", "اسپانیا"),
		["et"] = ("Ethiopia", "اتیوپی"),
		["eu"] = ("European Union", "اتحادیه اروپا"),
		["fi"] = ("Finland", "فنلاند"),
		["fj"] = ("Fiji", "فیجی"),
		["fk"] = ("Falkland Islands", "جزایر فالکلند"),
		["fm"] = ("Micronesia", "میکرونزی"),
		["fo"] = ("Faroe Islands", "جزایر فارو"),
		["fr"] = ("France", "فرانسه"),
		["ga"] = ("Gabon", "گابن"),
		["gb"] = ("United Kingdom", "بریتانیا"),
		["gd"] = ("Grenada", "گرنادا"),
		["ge"] = ("Georgia", "گرجستان"),
		["gf"] = ("French Guiana", "گویان فرانسه"),
		["gg"] = ("Guernsey", "گرنزی"),
		["gh"] = ("Ghana", "غنا"),
		["gi"] = ("Gibraltar", "جبل\u200cالطارق"),
		["gl"] = ("Greenland", "گرینلند"),
		["gm"] = ("Gambia", "گامبیا"),
		["gn"] = ("Guinea", "گینه"),
		["gp"] = ("Guadeloupe", "گوادلوپ"),
		["gq"] = ("Equatorial Guinea", "گینه استوایی"),
		["gr"] = ("Greece", "یونان"),
		["gs"] = ("South Georgia", "جورجیای جنوبی"),
		["gt"] = ("Guatemala", "گواتمالا"),
		["gu"] = ("Guam", "گوام"),
		["gw"] = ("Guinea-Bissau", "گینه بیسائو"),
		["gy"] = ("Guyana", "گویان"),
		["hk"] = ("Hong Kong", "هنگ\u200cکنگ"),
		["hm"] = ("Heard Island and McDonald Islands", "جزیره هرد"),
		["hn"] = ("Honduras", "هندوراس"),
		["hr"] = ("Croatia", "کرواسی"),
		["ht"] = ("Haiti", "هائیتی"),
		["hu"] = ("Hungary", "مجارستان"),
		["id"] = ("Indonesia", "اندونزی"),
		["ie"] = ("Ireland", "ایرلند"),
		["il"] = ("Israel", "اسرائیل"),
		["im"] = ("Isle of Man", "جزیره من"),
		["in"] = ("India", "هند"),
		["io"] = ("British Indian Ocean Territory", "قلمرو اقیانوس هند بریتانیا"),
		["iq"] = ("Iraq", "عراق"),
		["ir"] = ("Iran", "ایران"),
		["is"] = ("Iceland", "ایسلند"),
		["it"] = ("Italy", "ایتالیا"),
		["je"] = ("Jersey", "جرزی"),
		["jm"] = ("Jamaica", "جامائیکا"),
		["jo"] = ("Jordan", "اردن"),
		["jp"] = ("Japan", "ژاپن"),
		["ke"] = ("Kenya", "کنیا"),
		["kg"] = ("Kyrgyzstan", "قرقیزستان"),
		["kh"] = ("Cambodia", "کامبوج"),
		["ki"] = ("Kiribati", "کیریباتی"),
		["km"] = ("Comoros", "کومور"),
		["kn"] = ("Saint Kitts and Nevis", "سنت کیتس و نویس"),
		["kp"] = ("North Korea", "کره شمالی"),
		["kr"] = ("South Korea", "کره جنوبی"),
		["kw"] = ("Kuwait", "کویت"),
		["ky"] = ("Cayman Islands", "جزایر کیمن"),
		["kz"] = ("Kazakhstan", "قزاقستان"),
		["la"] = ("Laos", "لائوس"),
		["lb"] = ("Lebanon", "لبنان"),
		["lc"] = ("Saint Lucia", "سنت لوسیا"),
		["li"] = ("Liechtenstein", "لیختن\u200cاشتاین"),
		["lk"] = ("Sri Lanka", "سری\u200cلانکا"),
		["lr"] = ("Liberia", "لیبریا"),
		["ls"] = ("Lesotho", "لسوتو"),
		["lt"] = ("Lithuania", "لیتوانی"),
		["lu"] = ("Luxembourg", "لوکزامبورگ"),
		["lv"] = ("Latvia", "لتونی"),
		["ly"] = ("Libya", "لیبی"),
		["ma"] = ("Morocco", "مراکش"),
		["mc"] = ("Monaco", "موناکو"),
		["md"] = ("Moldova", "مولداوی"),
		["me"] = ("Montenegro", "مونته\u200cنگرو"),
		["mf"] = ("Saint Martin", "سن مارتین"),
		["mg"] = ("Madagascar", "ماداگاسکار"),
		["mh"] = ("Marshall Islands", "جزایر مارشال"),
		["mk"] = ("North Macedonia", "مقدونیه شمالی"),
		["ml"] = ("Mali", "مالی"),
		["mm"] = ("Myanmar", "میانمار"),
		["mn"] = ("Mongolia", "مغولستان"),
		["mo"] = ("Macau", "ماکائو"),
		["mp"] = ("Northern Mariana Islands", "جزایر ماریانا شمالی"),
		["mq"] = ("Martinique", "مارتینیک"),
		["mr"] = ("Mauritania", "موریتانی"),
		["ms"] = ("Montserrat", "مونتسرات"),
		["mt"] = ("Malta", "مالت"),
		["mu"] = ("Mauritius", "موریس"),
		["mv"] = ("Maldives", "مالدیو"),
		["mw"] = ("Malawi", "مالاوی"),
		["mx"] = ("Mexico", "مکزیک"),
		["my"] = ("Malaysia", "مالزی"),
		["mz"] = ("Mozambique", "موزامبیک"),
		["na"] = ("Namibia", "نامیبیا"),
		["nc"] = ("New Caledonia", "کالدونیای جدید"),
		["ne"] = ("Niger", "نیجر"),
		["nf"] = ("Norfolk Island", "جزیره نورفولک"),
		["ng"] = ("Nigeria", "نیجریه"),
		["ni"] = ("Nicaragua", "نیکاراگوئه"),
		["nl"] = ("Netherlands", "هلند"),
		["no"] = ("Norway", "نروژ"),
		["np"] = ("Nepal", "نپال"),
		["nr"] = ("Nauru", "نائورو"),
		["nu"] = ("Niue", "نیوئه"),
		["nz"] = ("New Zealand", "نیوزیلند"),
		["om"] = ("Oman", "عمان"),
		["pa"] = ("Panama", "پاناما"),
		["pe"] = ("Peru", "پرو"),
		["pf"] = ("French Polynesia", "پلی\u200cنزی فرانسه"),
		["pg"] = ("Papua New Guinea", "پاپوآ گینه نو"),
		["ph"] = ("Philippines", "فیلیپین"),
		["pk"] = ("Pakistan", "پاکستان"),
		["pl"] = ("Poland", "لهستان"),
		["pm"] = ("Saint Pierre and Miquelon", "سن پیر و میکلون"),
		["pn"] = ("Pitcairn Islands", "جزایر پیت\u200cکرن"),
		["pr"] = ("Puerto Rico", "پورتوریکو"),
		["ps"] = ("Palestine", "فلسطین"),
		["pt"] = ("Portugal", "پرتغال"),
		["pw"] = ("Palau", "پالائو"),
		["py"] = ("Paraguay", "پاراگوئه"),
		["qa"] = ("Qatar", "قطر"),
		["re"] = ("Réunion", "رئونیون"),
		["ro"] = ("Romania", "رومانی"),
		["rs"] = ("Serbia", "صربستان"),
		["ru"] = ("Russia", "روسیه"),
		["rw"] = ("Rwanda", "رواندا"),
		["sa"] = ("Saudi Arabia", "عربستان"),
		["sb"] = ("Solomon Islands", "جزایر سلیمان"),
		["sc"] = ("Seychelles", "سیشل"),
		["sd"] = ("Sudan", "سودان"),
		["se"] = ("Sweden", "سوئد"),
		["sg"] = ("Singapore", "سنگاپور"),
		["sh"] = ("Saint Helena, Ascension and Tristan da Cunha", "سنت هلنا"),
		["si"] = ("Slovenia", "اسلوونی"),
		["sj"] = ("Svalbard and Jan Mayen", "سوالبارد"),
		["sk"] = ("Slovakia", "اسلواکی"),
		["sl"] = ("Sierra Leone", "سیرالئون"),
		["sm"] = ("San Marino", "سان مارینو"),
		["sn"] = ("Senegal", "سنگال"),
		["so"] = ("Somalia", "سومالی"),
		["sr"] = ("Suriname", "سورینام"),
		["ss"] = ("South Sudan", "سودان جنوبی"),
		["st"] = ("São Tomé and Príncipe", "سائوتومه و پرنسیپ"),
		["sv"] = ("El Salvador", "السالوادور"),
		["sx"] = ("Sint Maarten", "سنت مارتن"),
		["sy"] = ("Syria", "سوریه"),
		["sz"] = ("Eswatini (Swaziland)", "اسواتینی"),
		["tc"] = ("Turks and Caicos Islands", "جزایر تورکس و کایکوس"),
		["td"] = ("Chad", "چاد"),
		["tf"] = ("French Southern and Antarctic Lands", "سرزمین\u200cهای جنوبی فرانسه"),
		["tg"] = ("Togo", "توگو"),
		["th"] = ("Thailand", "تایلند"),
		["tj"] = ("Tajikistan", "تاجیکستان"),
		["tk"] = ("Tokelau", "توکلائو"),
		["tl"] = ("Timor-Leste", "تیمور شرقی"),
		["tm"] = ("Turkmenistan", "ترکمنستان"),
		["tn"] = ("Tunisia", "تونس"),
		["to"] = ("Tonga", "تونگا"),
		["tr"] = ("Turkey", "ترکیه"),
		["tt"] = ("Trinidad and Tobago", "ترینیداد و توباگو"),
		["tv"] = ("Tuvalu", "تووالو"),
		["tw"] = ("Taiwan", "تایوان"),
		["tz"] = ("Tanzania", "تانزانیا"),
		["ua"] = ("Ukraine", "اوکراین"),
		["ug"] = ("Uganda", "اوگاندا"),
		["um"] = ("United States Minor Outlying Islands", "جزایر کوچک آمریکا"),
		["un"] = ("United Nations", "United Nations"),
		["us"] = ("United States", "آمریکا"),
		["uy"] = ("Uruguay", "اروگوئه"),
		["uz"] = ("Uzbekistan", "ازبکستان"),
		["va"] = ("Vatican City (Holy See)", "واتیکان"),
		["vc"] = ("Saint Vincent and the Grenadines", "سنت وینسنت"),
		["ve"] = ("Venezuela", "ونزوئلا"),
		["vg"] = ("British Virgin Islands", "جزایر ویرجین بریتانیا"),
		["vi"] = ("United States Virgin Islands", "جزایر ویرجین آمریکا"),
		["vn"] = ("Vietnam", "ویتنام"),
		["vu"] = ("Vanuatu", "وانواتو"),
		["wf"] = ("Wallis and Futuna", "والیس و فوتونا"),
		["ws"] = ("Samoa", "ساموآ"),
		["xk"] = ("Kosovo", "کوزوو"),
		["ye"] = ("Yemen", "یمن"),
		["yt"] = ("Mayotte", "مایوت"),
		["za"] = ("South Africa", "آفریقای جنوبی"),
		["zm"] = ("Zambia", "زامبیا"),
		["zw"] = ("Zimbabwe", "زیمبابوه")
	};

	private static readonly (string Needle, string Code)[] NameHints = new (string, string)[]
	{
		("los angeles", "us"), ("new york", "us"), ("san jose", "us"), ("washington", "us"),
		("chicago", "us"), ("seattle", "us"), ("dallas", "us"), ("miami", "us"),
		("osaka", "jp"), ("tokyo", "jp"), ("seoul", "kr"), ("dubai", "ae"),
		("المان", "de"), ("نیویورک", "us"), ("دبی", "ae"), ("توکیو", "jp"),
		("saint helena, ascension and tristan da cunha", "sh"),
		("united states minor outlying islands", "um"),
		("french southern and antarctic lands", "tf"),
		("heard island and mcdonald islands", "hm"),
		("saint vincent and the grenadines", "vc"),
		("british indian ocean territory", "io"),
		("united states virgin islands", "vi"),
		("côte d'ivoire (ivory coast)", "ci"),
		("قلمرو اقیانوس هند بریتانیا", "io"),
		("saint pierre and miquelon", "pm"),
		("central african republic", "cf"),
		("northern mariana islands", "mp"),
		("turks and caicos islands", "tc"),
		("cocos (keeling) islands", "cc"),
		("vatican city (holy see)", "va"),
		("سرزمین\u200cهای جنوبی فرانسه", "tf"),
		("bosnia and herzegovina", "ba"),
		("british virgin islands", "vg"),
		("svalbard and jan mayen", "sj"),
		("caribbean netherlands", "bq"),
		("republic of the congo", "cg"),
		("saint kitts and nevis", "kn"),
		("são tomé and príncipe", "st"),
		("جزایر ویرجین بریتانیا", "vg"),
		("eswatini (swaziland)", "sz"),
		("united arab emirates", "ae"),
		("جزایر تورکس و کایکوس", "tc"),
		("جمهوری آفریقای مرکزی", "cf"),
		("antigua and barbuda", "ag"),
		("trinidad and tobago", "tt"),
		("جزایر ماریانا شمالی", "mp"),
		("جزایر ویرجین آمریکا", "vi"),
		("dominican republic", "do"),
		("جزایر کارائیب هلند", "bq"),
		("equatorial guinea", "gq"),
		("wallis and futuna", "wf"),
		("آنتیگوا و باربودا", "ag"),
		("ترینیداد و توباگو", "tt"),
		("جزایر کوچک آمریکا", "um"),
		("سائوتومه و پرنسیپ", "st"),
		("christmas island", "cx"),
		("falkland islands", "fk"),
		("french polynesia", "pf"),
		("marshall islands", "mh"),
		("papua new guinea", "pg"),
		("pitcairn islands", "pn"),
		("saint barthélemy", "bl"),
		("north macedonia", "mk"),
		("solomon islands", "sb"),
		("بوسنی و هرزگوین", "ba"),
		("جمهوری دومینیکن", "do"),
		("سن پیر و میکلون", "pm"),
		("سنت کیتس و نویس", "kn"),
		("american samoa", "as"),
		("cayman islands", "ky"),
		("european union", "eu"),
		("norfolk island", "nf"),
		("united kingdom", "gb"),
		("united nations", "un"),
		("western sahara", "eh"),
		("والیس و فوتونا", "wf"),
		("پلی\u200cنزی فرانسه", "pf"),
		("کالدونیای جدید", "nc"),
		("bouvet island", "bv"),
		("faroe islands", "fo"),
		("french guiana", "gf"),
		("guinea-bissau", "gw"),
		("liechtenstein", "li"),
		("new caledonia", "nc"),
		("south georgia", "gs"),
		("united states", "us"),
		("åland islands", "ax"),
		("آفریقای جنوبی", "za"),
		("اتحادیه اروپا", "eu"),
		("جزایر فالکلند", "fk"),
		("جزایر پیت\u200cکرن", "pn"),
		("جزیره نورفولک", "nf"),
		("جورجیای جنوبی", "gs"),
		("ساموآی آمریکا", "as"),
		("مقدونیه شمالی", "mk"),
		("پاپوآ گینه نو", "pg"),
		("کنگو برازاویل", "cg"),
		("burkina faso", "bf"),
		("cook islands", "ck"),
		("saint martin", "mf"),
		("saudi arabia", "sa"),
		("sierra leone", "sl"),
		("sint maarten", "sx"),
		("south africa", "za"),
		("turkmenistan", "tm"),
		("جزایر سلیمان", "sb"),
		("جزایر مارشال", "mh"),
		("جزیره کریسمس", "cx"),
		("لیختن\u200cاشتاین", "li"),
		("کنگو کینشاسا", "cd"),
		("گویان فرانسه", "gf"),
		("گینه استوایی", "gq"),
		("afghanistan", "af"),
		("deutschland", "de"),
		("el salvador", "sv"),
		("isle of man", "im"),
		("netherlands", "nl"),
		("new zealand", "nz"),
		("north korea", "kp"),
		("philippines", "ph"),
		("puerto rico", "pr"),
		("saint lucia", "lc"),
		("south korea", "kr"),
		("south sudan", "ss"),
		("switzerland", "ch"),
		("timor-leste", "tl"),
		("بورکینافاسو", "bf"),
		("جزایر آلاند", "ax"),
		("جزایر کوکوس", "cc"),
		("سودان جنوبی", "ss"),
		("گینه بیسائو", "gw"),
		("antarctica", "aq"),
		("azerbaijan", "az"),
		("bangladesh", "bd"),
		("bratislava", "sk"),
		("cape verde", "cv"),
		("copenhagen", "dk"),
		("costa rica", "cr"),
		("guadeloupe", "gp"),
		("kazakhstan", "kz"),
		("kyrgyzstan", "kg"),
		("luxembourg", "lu"),
		("madagascar", "mg"),
		("martinique", "mq"),
		("mauritania", "mr"),
		("micronesia", "fm"),
		("montenegro", "me"),
		("montserrat", "ms"),
		("mozambique", "mz"),
		("san marino", "sm"),
		("seychelles", "sc"),
		("tajikistan", "tj"),
		("uzbekistan", "uz"),
		("السالوادور", "sv"),
		("تیمور شرقی", "tl"),
		("جبل\u200cالطارق", "gi"),
		("جزایر فارو", "fo"),
		("جزایر کیمن", "ky"),
		("جزیره بووه", "bv"),
		("سان مارینو", "sm"),
		("سن بارتلمی", "bl"),
		("سنت وینسنت", "vc"),
		("صحرای غربی", "eh"),
		("لوکزامبورگ", "lu"),
		("ماداگاسکار", "mg"),
		("مونته\u200cنگرو", "me"),
		("نیکاراگوئه", "ni"),
		("amsterdam", "nl"),
		("argentina", "ar"),
		("australia", "au"),
		("bucharest", "ro"),
		("frankfurt", "de"),
		("gibraltar", "gi"),
		("greenland", "gl"),
		("guatemala", "gt"),
		("hong kong", "hk"),
		("indonesia", "id"),
		("lithuania", "lt"),
		("ljubljana", "si"),
		("mauritius", "mu"),
		("nicaragua", "ni"),
		("palestine", "ps"),
		("sao paulo", "br"),
		("singapore", "sg"),
		("sri lanka", "lk"),
		("stockholm", "se"),
		("venezuela", "ve"),
		("آذربایجان", "az"),
		("افغانستان", "af"),
		("بلغارستان", "bg"),
		("تاجیکستان", "tj"),
		("ترکمنستان", "tm"),
		("جزایر کوک", "ck"),
		("جزیره هرد", "hm"),
		("سری\u200cلانکا", "lk"),
		("سن مارتین", "mf"),
		("سنت لوسیا", "lc"),
		("سنت مارتن", "sx"),
		("قرقیزستان", "kg"),
		("پورتوریکو", "pr"),
		("کاستاریکا", "cr"),
		("کره جنوبی", "kr"),
		("کره شمالی", "kp"),
		("anguilla", "ai"),
		("barbados", "bb"),
		("belgrade", "rs"),
		("botswana", "bw"),
		("budapest", "hu"),
		("bulgaria", "bg"),
		("cambodia", "kh"),
		("cameroon", "cm"),
		("chisinau", "md"),
		("colombia", "co"),
		("djibouti", "dj"),
		("dominica", "dm"),
		("dr congo", "cd"),
		("emirates", "ae"),
		("ethiopia", "et"),
		("guernsey", "gg"),
		("helsinki", "fi"),
		("honduras", "hn"),
		("istanbul", "tr"),
		("kingdome", "gb"),
		("kiribati", "ki"),
		("malaysia", "my"),
		("maldives", "mv"),
		("mongolia", "mn"),
		("montreal", "ca"),
		("pakistan", "pk"),
		("paraguay", "py"),
		("portugal", "pt"),
		("santiago", "cl"),
		("singapur", "sg"),
		("slovakia", "sk"),
		("slovenia", "si"),
		("suriname", "sr"),
		("tanzania", "tz"),
		("tashkent", "uz"),
		("thailand", "th"),
		("viet nam", "vn"),
		("zimbabwe", "zw"),
		("آرژانتین", "ar"),
		("ارمنستان", "am"),
		("ازبکستان", "uz"),
		("استرالیا", "au"),
		("اسواتینی", "sz"),
		("باربادوس", "bb"),
		("بریتانیا", "gb"),
		("بوتسوانا", "bw"),
		("تانزانیا", "tz"),
		("جامائیکا", "jm"),
		("جزیره من", "im"),
		("دومینیکا", "dm"),
		("زیمبابوه", "zw"),
		("ساحل عاج", "ci"),
		("سنت هلنا", "sh"),
		("سوالبارد", "sj"),
		("سیرالئون", "sl"),
		("قزاقستان", "kz"),
		("مارتینیک", "mq"),
		("مجارستان", "hu"),
		("مغولستان", "mn"),
		("موریتانی", "mr"),
		("موزامبیک", "mz"),
		("مونتسرات", "ms"),
		("میکرونزی", "fm"),
		("نیوزیلند", "nz"),
		("پاراگوئه", "py"),
		("کوراسائو", "cw"),
		("کیریباتی", "ki"),
		("گواتمالا", "gt"),
		("albania", "al"),
		("algeria", "dz"),
		("america", "us"),
		("andorra", "ad"),
		("armenia", "am"),
		("austria", "at"),
		("bahamas", "bs"),
		("bahrain", "bh"),
		("belarus", "by"),
		("belgium", "be"),
		("bermuda", "bm"),
		("bolivia", "bo"),
		("britain", "gb"),
		("burundi", "bi"),
		("comoros", "km"),
		("croatia", "hr"),
		("curaçao", "cw"),
		("czechia", "cz"),
		("denmark", "dk"),
		("ecuador", "ec"),
		("england", "gb"),
		("eritrea", "er"),
		("estonia", "ee"),
		("finland", "fi"),
		("georgia", "ge"),
		("germany", "de"),
		("grenada", "gd"),
		("holland", "nl"),
		("hungary", "hu"),
		("iceland", "is"),
		("ireland", "ie"),
		("jamaica", "jm"),
		("lebanon", "lb"),
		("lesotho", "ls"),
		("liberia", "lr"),
		("mayotte", "yt"),
		("moldova", "md"),
		("morocco", "ma"),
		("myanmar", "mm"),
		("namibia", "na"),
		("nigeria", "ng"),
		("romania", "ro"),
		("réunion", "re"),
		("senegal", "sn"),
		("somalia", "so"),
		("tallinn", "ee"),
		("tbilisi", "ge"),
		("tokelau", "tk"),
		("toronto", "ca"),
		("tunisia", "tn"),
		("turkiye", "tr"),
		("türkiye", "tr"),
		("ukraine", "ua"),
		("uruguay", "uy"),
		("vanuatu", "vu"),
		("vietnam", "vn"),
		("vilnius", "lt"),
		("yerevan", "am"),
		("آنگویلا", "ai"),
		("اروگوئه", "uy"),
		("اسرائیل", "il"),
		("اسلواکی", "sk"),
		("اسلوونی", "si"),
		("اسپانیا", "es"),
		("الجزایر", "dz"),
		("اندونزی", "id"),
		("اوکراین", "ua"),
		("اوگاندا", "ug"),
		("اکوادور", "ec"),
		("ایتالیا", "it"),
		("بنگلادش", "bd"),
		("بوروندی", "bi"),
		("توکلائو", "tk"),
		("جنوبگان", "aq"),
		("دانمارک", "dk"),
		("رئونیون", "re"),
		("سنگاپور", "sg"),
		("سورینام", "sr"),
		("صربستان", "rs"),
		("عربستان", "sa"),
		("فیلیپین", "ph"),
		("لیتوانی", "lt"),
		("مولداوی", "md"),
		("میانمار", "mm"),
		("نامیبیا", "na"),
		("هندوراس", "hn"),
		("هنگ\u200cکنگ", "hk"),
		("واتیکان", "va"),
		("وانواتو", "vu"),
		("ونزوئلا", "ve"),
		("پاکستان", "pk"),
		("کیپ ورد", "cv"),
		("گرجستان", "ge"),
		("گرینلند", "gl"),
		("گوادلوپ", "gp"),
		("almaty", "kz"),
		("angola", "ao"),
		("athens", "gr"),
		("belize", "bz"),
		("bhutan", "bt"),
		("brazil", "br"),
		("brunei", "bn"),
		("canada", "ca"),
		("cyprus", "cy"),
		("dublin", "ie"),
		("france", "fr"),
		("gambia", "gm"),
		("german", "de"),
		("greece", "gr"),
		("guinea", "gn"),
		("guyana", "gy"),
		("israel", "il"),
		("jersey", "je"),
		("jordan", "jo"),
		("kosovo", "xk"),
		("kuwait", "kw"),
		("latvia", "lv"),
		("lisbon", "pt"),
		("london", "gb"),
		("madrid", "es"),
		("malawi", "mw"),
		("mexico", "mx"),
		("monaco", "mc"),
		("moscow", "ru"),
		("mumbai", "in"),
		("norway", "no"),
		("panama", "pa"),
		("poland", "pl"),
		("russia", "ru"),
		("rwanda", "rw"),
		("serbia", "rs"),
		("sweden", "se"),
		("sydney", "au"),
		("taiwan", "tw"),
		("turkey", "tr"),
		("tuvalu", "tv"),
		("uganda", "ug"),
		("vienna", "at"),
		("warsaw", "pl"),
		("zagreb", "hr"),
		("zambia", "zm"),
		("zurich", "ch"),
		("آلبانی", "al"),
		("آمریکا", "us"),
		("آندورا", "ad"),
		("آنگولا", "ao"),
		("اتیوپی", "et"),
		("اریتره", "er"),
		("استونی", "ee"),
		("امارات", "ae"),
		("امریکا", "us"),
		("انگلیس", "gb"),
		("ایرلند", "ie"),
		("ایسلند", "is"),
		("باهاما", "bs"),
		("برمودا", "bm"),
		("برونئی", "bn"),
		("بلاروس", "by"),
		("بولیوی", "bo"),
		("تایلند", "th"),
		("تایوان", "tw"),
		("تووالو", "tv"),
		("جیبوتی", "dj"),
		("رواندا", "rw"),
		("رومانی", "ro"),
		("زامبیا", "zm"),
		("سومالی", "so"),
		("فرانسه", "fr"),
		("فلسطین", "ps"),
		("فنلاند", "fi"),
		("لهستان", "pl"),
		("لیبریا", "lr"),
		("مالاوی", "mw"),
		("مالدیو", "mv"),
		("ماکائو", "mo"),
		("موناکو", "mc"),
		("نائورو", "nr"),
		("نیجریه", "ng"),
		("هائیتی", "ht"),
		("ویتنام", "vn"),
		("پالائو", "pw"),
		("پاناما", "pa"),
		("پرتغال", "pt"),
		("کامبوج", "kh"),
		("کامرون", "cm"),
		("کانادا", "ca"),
		("کرواسی", "hr"),
		("کلمبیا", "co"),
		("گامبیا", "gm"),
		("گرنادا", "gd"),
		("aruba", "aw"),
		("benin", "bj"),
		("chile", "cl"),
		("china", "cn"),
		("czech", "cz"),
		("dhaka", "bd"),
		("dubai", "ae"),
		("egypt", "eg"),
		("gabon", "ga"),
		("ghana", "gh"),
		("haiti", "ht"),
		("hanoi", "vn"),
		("india", "in"),
		("italy", "it"),
		("japan", "jp"),
		("kenya", "ke"),
		("korea", "kr"),
		("libya", "ly"),
		("macau", "mo"),
		("malta", "mt"),
		("milan", "it"),
		("nauru", "nr"),
		("nepal", "np"),
		("niger", "ne"),
		("palau", "pw"),
		("paris", "fr"),
		("qatar", "qa"),
		("samoa", "ws"),
		("seoul", "kr"),
		("sofia", "bg"),
		("spain", "es"),
		("sudan", "sd"),
		("syria", "sy"),
		("tokyo", "jp"),
		("tonga", "to"),
		("yemen", "ye"),
		("آروبا", "aw"),
		("آلمان", "de"),
		("اتریش", "at"),
		("ایران", "ir"),
		("بحرین", "bh"),
		("برزیل", "br"),
		("بلژیک", "be"),
		("بوتان", "bt"),
		("ترکیه", "tr"),
		("تونگا", "to"),
		("روسیه", "ru"),
		("ساموآ", "ws"),
		("سنگال", "sn"),
		("سوئیس", "ch"),
		("سودان", "sd"),
		("سوریه", "sy"),
		("لائوس", "la"),
		("لبنان", "lb"),
		("لتونی", "lv"),
		("لسوتو", "ls"),
		("مالزی", "my"),
		("مایوت", "yt"),
		("مراکش", "ma"),
		("موریس", "mu"),
		("مکزیک", "mx"),
		("نیوئه", "nu"),
		("کوزوو", "xk"),
		("کومور", "km"),
		("گرنزی", "gg"),
		("گویان", "gy"),
		("یونان", "gr"),
		("baku", "az"),
		("chad", "td"),
		("cuba", "cu"),
		("fiji", "fj"),
		("guam", "gu"),
		("iran", "ir"),
		("iraq", "iq"),
		("kiev", "ua"),
		("kyiv", "ua"),
		("laos", "la"),
		("mali", "ml"),
		("niue", "nu"),
		("oman", "om"),
		("oslo", "no"),
		("peru", "pe"),
		("riga", "lv"),
		("togo", "tg"),
		("اردن", "jo"),
		("بلیز", "bz"),
		("بنین", "bj"),
		("تونس", "tn"),
		("توگو", "tg"),
		("جرزی", "je"),
		("سوئد", "se"),
		("سیشل", "sc"),
		("شیلی", "cl"),
		("عراق", "iq"),
		("عمان", "om"),
		("فیجی", "fj"),
		("قبرس", "cy"),
		("لیبی", "ly"),
		("مالت", "mt"),
		("مالی", "ml"),
		("نروژ", "no"),
		("نپال", "np"),
		("نیجر", "ne"),
		("هلند", "nl"),
		("ژاپن", "jp"),
		("کنیا", "ke"),
		("کوبا", "cu"),
		("کویت", "kw"),
		("گابن", "ga"),
		("گوام", "gu"),
		("گینه", "gn"),
		("uae", "ae"),
		("غنا", "gh"),
		("قطر", "qa"),
		("مصر", "eg"),
		("هند", "in"),
		("پرو", "pe"),
		("چاد", "td"),
		("چین", "cn"),
		("کره", "kr"),
		("یمن", "ye"),
		("چک", "cz")
	};

	private static readonly (string English, string Persian)[] QualifierWords = new (string, string)[]
	{
		("new", "جدید"),
		("no ads", "بدون تبلیغات"),
		("noads", "بدون تبلیغات"), ("ad free", "بدون تبلیغات"),
		("no ad", "بدون تبلیغات"),
		("mtn irancell", "ایرانسل"),
		("irancell", "ایرانسل"),
		("hamrah aval", "همراه اول"),
		("hamrahaval", "همراه اول"), ("hamrah e aval", "همراه اول"),
		("mci", "همراه اول"),
		("rightel", "رایتل"),
		("shatel", "شاتل"), ("shuttle", "شاتل"),
        ("arvan cloud", "ابر آروان"), ("arvancloud", "ابر آروان"), ("arvan", "آروان"),
        ("cloudflare", "کلادفلر"), ("hetzner", "هتزنر"), ("ovh", "او وی اچ"),
        ("digital ocean", "دیجیتال اوشن"), ("digitalocean", "دیجیتال اوشن"),
        ("vultr", "ولتر"), ("contabo", "کانتابو"), ("microsoft azure", "مایکروسافت آژور"),
        ("amazon", "آمازون"), ("google", "گوگل"), ("linode", "لینود"),
		("mobinnet", "مبین نت"), ("asiatech", "آسیاتک"), ("pars online", "پارس آنلاین"),
		("parsonline", "پارس آنلاین"), ("respina", "رسپینا"), ("hiweb", "های وب"),
		("zitel", "زیتل"), ("wifi", "وای فای"), ("wi fi", "وای فای"),
		("all operators", "همه اپراتورها"), ("all networks", "همه شبکه‌ها"),
		("low latency", "تأخیر کم"), ("high speed", "سرعت بالا"), ("auto select", "انتخاب خودکار"),
		("optimized", "بهینه‌شده"), ("dedicated", "اختصاصی"), ("recommended", "پیشنهادی"),
		("youtube", "یوتیوب"), ("netflix", "نتفلیکس"), ("vip", "ویژه"),
		("mtn", "ایرانسل"),
		("cloud", "کلود"),
		("cdn", "شبکه توزیع محتوا"),
        ("nim baha", "نیم بها"), ("nim-baha", "نیم بها"), ("nimbaha", "نیم بها"),
        ("half price", "نیم بها"), ("half-price", "نیم بها"), ("half traffic", "نیم بها"),
        ("unlock", "رفع محدودیت"), ("fragment", "فرگمنت"), ("reality", "ریلیتی"),
		("fastly", "فستلی"),
		("gaming", "گیمینگ"),
		("premium", "ویژه"),
		("standard", "استاندارد"),
		("direct", "مستقیم"),
		("backup", "پشتیبان"),
		("main", "اصلی"),
		("fast", "سریع"),
		("stable", "پایدار"),
		("free", "رایگان"),
		("test", "آزمایشی"),
		("mobile", "موبایل"),
		("desktop", "دسکتاپ"),
		("server", "سرور"),
		("node", "نود"),
		("tunnel", "تانل"),
		("region", "منطقه"),
		("regional", "منطقه\u200cای"),
		("streaming", "استریم"),
		("download", "دانلود"),
		("unlimited", "نامحدود"),
		("reserve", "ذخیره"),
		("account", "حساب"),
		("traffic", "ترافیک"),
		("expire", "انقضا"),
		("volume", "حجم")
	};

	private static readonly LabelTranslator QualifierTranslator = new(QualifierWords);
	private static readonly (string Needle, string Code)[] SortedNameHints = NameHints
		.Select(h => (LabelTranslator.Normalise(h.Needle), h.Code)).OrderByDescending(h => h.Item1.Length).ToArray();
	private static readonly Regex BareCodePattern = new(@"(?<![\p{L}\d.])([A-Za-z]{2})(?![\p{L}\d])", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static readonly HashSet<string> AmbiguousCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"GB", "NO", "IN", "IT", "IS", "AT", "BE", "ME", "SO", "TO",
		"ON", "OR", "AS", "BY", "DO", "ID", "LA", "MY", "TV", "AM",
		"PC", "AD", "SH", "US"
	};

	public static string? Resolve(string? countryCode, string? serverName)
	{
		return Resolve(countryCode, serverName, null);
	}

	public static string? Resolve(string? countryCode, string? serverName, string? host)
	{
		if (!string.IsNullOrWhiteSpace(countryCode) && countryCode.Length == 2 && Names.ContainsKey(countryCode))
		{
			return countryCode.ToLowerInvariant();
		}
		if (string.IsNullOrWhiteSpace(serverName))
		{
			string text = IpCountryLookup.Resolve(host);
			if (text == null || !Names.ContainsKey(text))
			{
				return null;
			}
			return text;
		}
		string text2 = FromFlagEmoji(serverName);
		if (text2 != null && Names.ContainsKey(text2))
		{
			return text2;
		}
        // Country inference uses only human-readable label text, never addresses or links.
        serverName = LabelTranslator.Normalise(ServerLabel.Display(LabelTranslator.WithoutProtected(serverName)));
		string? leadingCode = Regex.Match(serverName, @"^([A-Z]{2})(?=$|[\s_\-/()0-9])", RegexOptions.CultureInvariant) is { Success: true } codeMatch
			? codeMatch.Groups[1].Value.ToLowerInvariant() : null;
		if (leadingCode != null && Names.ContainsKey(leadingCode) && !Regex.IsMatch(serverName, @"^NO\s+ads?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return leadingCode;
        string label = serverName.ToLowerInvariant();
        if (Regex.IsMatch(serverName, @"(?:^|[\s_\-|(])(?:US|USA)(?=$|[\s_\-|)0-9])", RegexOptions.CultureInvariant)) return "us";
		foreach (var (needle, result) in SortedNameHints)
		{
			if (Mentions(label, needle))
			{
				return result;
			}
		}
		string text3 = MatchBareCountryCode(serverName);
		if (text3 != null)
		{
			return text3;
		}
		string text4 = IpCountryLookup.Resolve(host);
		if (text4 == null || !Names.ContainsKey(text4))
		{
			return null;
		}
		return text4;
	}

	private static bool Mentions(string label, string needle)
	{
		for (int num = label.IndexOf(needle, StringComparison.OrdinalIgnoreCase); num >= 0; num = label.IndexOf(needle, num + 1, StringComparison.OrdinalIgnoreCase))
		{
			bool num2 = num > 0 && char.IsLetter(label[num - 1]);
			int num3 = num + needle.Length;
			bool flag = num3 < label.Length && char.IsLetter(label[num3]);
			if (!num2 && !flag)
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsFlagAt(string text, int index)
	{
		if (index + 3 < text.Length && char.IsSurrogatePair(text, index) && char.IsSurrogatePair(text, index + 2))
		{
			int num = char.ConvertToUtf32(text, index);
			if (num >= 127462 && num <= 127487)
			{
				num = char.ConvertToUtf32(text, index + 2);
				if (num >= 127462)
				{
					return num <= 127487;
				}
				return false;
			}
		}
		return false;
	}

	public static string? FromFlagEmoji(string? label)
	{
		string text = label ?? string.Empty;
		for (int i = 0; i + 3 < text.Length; i++)
		{
			if (IsFlagAt(text, i))
			{
				int num = char.ConvertToUtf32(text, i);
				int num2 = char.ConvertToUtf32(text, i + 2);
				return string.Concat((char)(97 + (num - 127462)), (char)(97 + (num2 - 127462)));
			}
		}
		return null;
	}

	public static string StripFlagEmoji(string? label)
	{
		string text = label ?? string.Empty;
		if (text.Length < 4)
		{
			return text;
		}
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		for (int i = 0; i < text.Length; i++)
		{
			if (IsFlagAt(text, i))
			{
				i += 3;
			}
			else
			{
				stringBuilder.Append(text[i]);
			}
		}
		return stringBuilder.ToString();
	}

	public static string DisplayName(string? code)
	{
		if (code == null || !Names.TryGetValue(code, out (string, string) value))
		{
			return string.Empty;
		}
		if (Strings.Current.Language != AppLanguage.Persian)
		{
			return value.Item1;
		}
		return value.Item2;
	}

	public static string? FlagUri(string? code)
	{
		if (code != null && Names.ContainsKey(code))
		{
			return "pack://application:,,,/nexora;component/assets/flags/" + code.ToLowerInvariant() + ".png";
		}
		return null;
	}

	public static IEnumerable<string> Aliases(string code)
	{
		if (Names.TryGetValue(code, out var pair))
		{
			yield return pair.English;
			yield return pair.Persian;
		}
		yield return code.ToUpperInvariant();
		(string Needle, string Code)[] nameHints = NameHints;
		for (int i = 0; i < nameHints.Length; i++)
		{
			(string Needle, string Code) tuple = nameHints[i];
			var (text, _) = tuple;
			if (string.Equals(tuple.Code, code, StringComparison.OrdinalIgnoreCase))
			{
				yield return text;
			}
		}
	}

    public static string LocaliseQualifier(string qualifier)
    {
        string translated = QualifierTranslator.Translate(qualifier);
        return LabelTranslator.TransformUnprotected(translated, part => Regex.Replace(part,
            @"(?<![\p{L}\p{Nd}.])(?<value>[0-9]+(?:[.,][0-9]+)?)\s*[xX](?![\p{L}\p{Nd}])(?!(?:\s*\((?:ضریب مصرف|traffic multiplier)))",
            m => m.Value + (Strings.Current.Language == Nexora.Core.Configuration.AppLanguage.Persian
                ? " (ضریب مصرف " + m.Groups["value"].Value + " برابر)"
                : " (traffic multiplier " + m.Groups["value"].Value + ")"), RegexOptions.CultureInvariant));
    }

	public static bool IsKnownQualifierWord(string word)
	{
		if (!QualifierWords.Any(((string English, string Persian) w) => string.Equals(w.English, word, StringComparison.OrdinalIgnoreCase)))
		{
			return QualifierWords.Any(((string English, string Persian) w) => string.Equals(w.Persian, word, StringComparison.Ordinal));
		}
		return true;
	}

	public static bool IsCountryWord(string word)
	{
		if (Names.ContainsKey(word.ToLowerInvariant()))
		{
			return true;
		}
		foreach (var value in Names.Values)
		{
			if (string.Equals(value.English, word, StringComparison.OrdinalIgnoreCase) || string.Equals(value.Persian, word, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return NameHints.Any(((string Needle, string Code) h) => string.Equals(h.Needle, word, StringComparison.OrdinalIgnoreCase));
	}

	public static bool IsTunnel(string label)
	{
		if (!label.Contains("tunnel", StringComparison.OrdinalIgnoreCase) && !label.Contains("تانل", StringComparison.Ordinal))
		{
			return label.Contains("تونل", StringComparison.Ordinal);
		}
		return true;
	}

	public static bool IsAdFree(string label)
	{
		if (!label.Contains("no ads", StringComparison.OrdinalIgnoreCase) && !label.Contains("no-ads", StringComparison.OrdinalIgnoreCase) && !label.Contains("noads", StringComparison.OrdinalIgnoreCase))
		{
			return label.Contains("بدون تبلیغات", StringComparison.Ordinal);
		}
		return true;
	}

	private static string? MatchBareCountryCode(string label)
	{
		foreach (Match match in BareCodePattern.Matches(label))
		{
			string code = match.Groups[1].Value;
			if (Names.ContainsKey(code) && !AmbiguousCodes.Contains(code)) return code.ToLowerInvariant();
		}
		return null;
	}
}
