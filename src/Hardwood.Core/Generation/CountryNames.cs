namespace Hardwood.Core.Generation;

/// <summary>
/// H399/H407 (run 375): the names of countries that share a regional <see cref="Heritage"/>. The region still decides a player's
/// looks and nationality; his name then comes from his own country ("Senegal's twelve have Nigerian names", two Cohens starting
/// for Turkey, Kazakh names for Estonia). Generic names only; a country without a list keeps its heritage's. In plain letters: <see cref="Names.Written"/> puts the marks on.
/// </summary>
public static class CountryNames
{
    public sealed record Pool(string[] First, string[] Last);

    private static string[] N(string list) => list.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static readonly Dictionary<string, Pool> Pools = Build();

    /// <summary>The country's own names, or null when its heritage's list is already its own.</summary>
    public static Pool? For(string nationality) => Pools.GetValueOrDefault(nationality);

    public static IReadOnlyCollection<string> Countries => Pools.Keys;

    private static Dictionary<string, Pool> Build()
    {
        var d = new Dictionary<string, Pool>(StringComparer.Ordinal);
        void Add(string country, string first, string last) => d[country] = new Pool(N(first), N(last));
        void Copy(string country, string heritage)
        {
            var h = Heritages.All.First(x => x.Key == heritage);
            d[country] = new Pool(h.FirstNames, h.LastNames);
        }

        // West and Central Africa
        Add("Senegal", "Ousmane,Ibou,Amadou,Mamadou,Moussa,Cheikh,Abdoulaye,Babacar,Ismaila,Youssouf,Lamine,Pape,Khadim,Modou,Serigne,Assane,Alioune,El Hadji,Malick,Souleymane,Bamba,Omar,Aliou,Idrissa",
            "Dieng,Fall,Ndour,Diop,Sarr,Sow,Ba,Gueye,Seck,Mbaye,Ndiaye,Faye,Diouf,Cisse,Kane,Thiam,Niang,Samb,Diallo,Sy,Mbodj,Diagne,Sene,Badji,Ndoye,Gaye,Dia,Wade,Lo,Tall");
        Add("Mali", "Amadou,Mamadou,Moussa,Cheick,Seydou,Boubacar,Ibrahim,Abdoulaye,Modibo,Adama,Souleymane,Bakary,Drissa,Oumar,Lassana,Siaka,Mahamadou,Sekou,Daouda,Issa,Salif,Yacouba",
            "Keita,Coulibaly,Traore,Diarra,Dembele,Sissoko,Sangare,Toure,Konate,Cisse,Maiga,Kone,Doumbia,Camara,Sidibe,Kante,Samake,Diakite,Fofana,Sacko,Bagayoko,Dicko,Haidara,Niare,Tounkara,Berthe");
        Add("Nigeria", "Precious,Chimezie,Udoka,Emeka,Chukwuemeka,Ifeanyi,Tobi,Femi,Olumide,Kelechi,Chidi,Obinna,Uche,Ikenna,Nnamdi,Segun,Tunde,Kunle,Ayo,Dayo,Musa,Ibrahim,Victor,Michael,Daniel,Emmanuel",
            "Okafor,Eze,Okoro,Obi,Nwankwo,Okeke,Nwosu,Adeyemi,Okonkwo,Adeleke,Balogun,Ogunleye,Afolabi,Chukwu,Nwachukwu,Onyeka,Okoye,Uzoma,Ibe,Adewale,Oladele,Bello,Abubakar,Ekwueme,Osagie,Igwe,Onuoha,Ojo,Bankole,Anyanwu");
        Add("Cameroon", "Joel,Landry,Christian,Aboubakar,Serge,Jean,Cyrille,Parfait,Arnaud,Ulrich,Franck,Loic,Brice,Gaetan,Herve,Junior,Kevin,Williams,Yannick,Steve,Patrick,Alain,Boris,Fabrice",
            "Ngando,Tchoupo,Mbah,Nkoulou,Tchatchoua,Fotso,Kamga,Njoya,Mbarga,Essomba,Atangana,Ndongo,Talla,Kamdem,Tchoua,Nkeng,Eyenga,Ebanda,Mvogo,Ngassa,Wamba,Ekambi,Manga,Abanda,Tagne,Simo");
        Add("Congo DR", "Serge,Bismack,Christian,Dieumerci,Cedric,Herve,Jonathan,Tresor,Patrick,Arnold,Chancel,Merveille,Exauce,Glody,Gloire,Rodrigue,Pitchou,Olivier,Fabrice,Emmanuel,Yannick,Jordan",
            "Kabongo,Mbuyi,Ilunga,Kalala,Tshibanda,Mukendi,Kasongo,Ngoy,Mulumba,Kabeya,Nzuzi,Mbala,Makiese,Luyindama,Bolamba,Kazadi,Tshimanga,Banza,Nkounkou,Lumbala,Mayele,Kitoko,Mpoyi,Matondo");
        // Southern and East Africa, Ivory Coast
        Add("Ivory Coast", "Souleymane,Drissa,Ibrahim,Mathieu,Jean,Emmanuel,Serge,Yao,Kouame,Cedric,Franck,Solo,Guy,Stephane,Abdoul,Moussa,Adama,Wilfried,Arthur,Maxence,Charles,Didier",
            "Kone,Coulibaly,Kouassi,Traore,Diabate,Yao,Kouame,Konan,Kouadio,Bamba,Ouattara,Toure,Dao,Gnagne,Aka,Assi,Koffi,Diomande,Fofana,Soro,N'Guessan,Tape,Gbane,Zadi,Brou,Dosso");
        Add("Angola", "Childe,Yanick,Olimpio,Bruno,Gerson,Leonel,Carlos,Joaquim,Domingos,Edson,Helder,Nelson,Jilson,Armando,Eduardo,Felizardo,Hermenegildo,Milton,Reggie,Abou,Silvio,Wilson",
            "Dundao,Moreira,Cipriano,Gomes,Dos Santos,Mendes,Lopes,Silva,Neto,Domingos,Francisco,Antonio,Manuel,Pedro,Sebastiao,Miguel,Ambrosio,Goncalves,Fernandes,Bastos,Morais,Kissanga,Quipungo,Tati,Paulo,Cardoso");
        Add("Rwanda", "Kenny,Axel,Dieudonne,Jean,Claude,Emmanuel,Olivier,Eric,Patrick,Steven,Wilson,Aristide,Pascal,Yves,Elie,Bruce,Cedric,Guibert,Osborn,Armel,Thierry,Fabrice",
            "Gasana,Mukama,Ndayisaba,Hakizimana,Niyonzima,Habimana,Mugabe,Nshuti,Kaje,Shyaka,Uwimana,Ntwari,Bizimana,Mugisha,Manzi,Rutayisire,Nkurunziza,Ndizeye,Karekezi,Munyaneza,Ishimwe,Kayitare");
        Add("South Africa", "Thabo,Sipho,Kagiso,Lebo,Lebohang,Bongani,Sizwe,Themba,Mandla,Katlego,Tshepo,Neo,Pieter,Johan,Ryan,Chris,Ayanda,Samkelo,Nhlanhla,Lindo,Brendan,Tebogo",
            "Nkosi,Dlamini,Mokoena,Khumalo,Ndlovu,Mthembu,Zulu,Sithole,Mahlangu,Molefe,Botha,van Wyk,Smith,Naidoo,Mabaso,Cele,Mkhize,Radebe,Maseko,Pretorius,Motaung,Tshabalala,Ngcobo,Shabalala");
        // North Africa
        Add("Egypt", "Ahmed,Mohamed,Omar,Youssef,Karim,Anas,Assem,Ehab,Mahmoud,Ali,Hassan,Mostafa,Tarek,Amr,Hossam,Khaled,Sherif,Ibrahim,Adam,Marwan,Seif,Moataz",
            "Hassan,Mahmoud,Ibrahim,Abdelfattah,Mohsen,Saleh,Farouk,Abdallah,Kamel,El Sayed,Mansour,Shawky,Gaber,Fathy,Ramadan,Soliman,Abdelhamid,Zaki,Aboelnasr,Metwally,Helmy,Badawy,Osman,Younes");
        Add("Tunisia", "Makram,Hamza,Amine,Mehdi,Bilel,Walid,Mourad,Radhouane,Nizar,Omar,Youssef,Achref,Oussama,Firas,Wassim,Skander,Aymen,Zied,Ahmed,Mohamed,Salah,Lassaad",
            "Ben Romdhane,Trabelsi,Gharbi,Lahyani,Mansouri,Ben Salah,Jaziri,Chebbi,Hammami,Ayari,Ben Amor,Mejri,Abbassi,Khelifi,Bouazizi,Slimani,Dridi,Maaloul,Jlassi,Ferjani,Sassi,Chaouachi,Zouari,Hadidane");
        Add("Morocco", "Amine,Mehdi,Ayoub,Walid,Hamza,Youssef,Omar,Karim,Zakaria,Anass,Reda,Soufiane,Abdelhakim,Yassine,Nabil,Ilyas,Othmane,Khalid,Jihad,Badr,Achraf,Hicham",
            "El Amrani,Bennani,Alaoui,Idrissi,Rahmani,Benjelloun,Tazi,El Fassi,Berrada,Lahlou,Chraibi,El Mansouri,Naciri,Bouzidi,Ouazzani,Sebti,Kadiri,El Khattabi,Zaoui,Benkirane,Cherkaoui,Filali,Skalli");
        // Turkey, Israel, Lebanon
        Add("Turkey", "Cedi,Ersan,Furkan,Sertac,Omer,Ali,Mert,Emre,Burak,Kerem,Can,Baris,Onur,Kaan,Arda,Ege,Yusuf,Berk,Bugra,Tolga,Metecan,Dogus,Sinan,Melih,Semih,Enes,Berkan,Okan",
            "Yilmaz,Kaya,Demir,Sahin,Celik,Aydin,Ozturk,Yildiz,Arslan,Dogan,Kilic,Aslan,Cetin,Kara,Koc,Kurt,Ozdemir,Simsek,Polat,Erdem,Korkmaz,Aksoy,Gunes,Tekin,Bulut,Yavuz,Acar,Turan,Uysal,Karaca,Bozkurt,Sezer,Toprak,Keskin");
        Add("Israel", "Deni,Yam,Tamir,Itay,Lior,Noam,Gal,Omri,Yovel,Guy,Raz,Nimrod,Rafi,Idan,Amit,Bar,Tomer,Roi,Golan,Yotam,Oz,Shawn,Daniel,Jake,Ethan,Ido",
            "Cohen,Levi,Mizrahi,Peretz,Biton,Friedman,Avraham,Katz,Azoulay,Shapiro,Ben-David,Dahan,Malka,Gabay,Amar,Segal,Harel,Ohayon,Hadad,Yosef,Golan,Barak,Shalev,Regev,Sharon,Tal,Ben-Ami,Zohar,Sasson,Alon");
        Add("Lebanon", "Wael,Ali,Elie,Fadi,Karim,Jad,Rodrigue,Jean,Charles,Ahmad,Hayk,Sergio,Amir,Marc,Joe,Nadim,Rami,Tarek,Omar,Anthony,Georges,Ziad",
            "Khoury,Haddad,Saade,Nassar,Karam,Aoun,Abboud,Gemayel,Saliba,Hajj,Mansour,Khalil,Sfeir,Rahme,Daher,Frangieh,Maalouf,Azar,Tannous,Chidiac,Saoud,Haidar,Younes,Bou Khalil");
        // The Nordic countries
        Add("Finland", "Mikael,Sasu,Ville,Juho,Elias,Anton,Oskari,Antti,Teemu,Jukka,Petteri,Shawn,Edon,Alexander,Tuukka,Topias,Aleksi,Eero,Henri,Joonas,Niko,Matti,Severi,Aatu",
            "Virtanen,Korhonen,Makinen,Heikkinen,Laine,Lehtonen,Salo,Nieminen,Koskinen,Jarvinen,Lehtinen,Saarinen,Salminen,Heinonen,Niemi,Heikkila,Kinnunen,Turunen,Salonen,Laitinen,Tuominen,Rantanen,Karjalainen,Jokinen,Mattila,Savolainen");
        Add("Sweden", "Erik,Anton,Oskar,Elias,Viktor,Gustav,Oliver,William,Emil,Lucas,Johan,Axel,Ludvig,Simon,Melwin,Jonathan,Marcus,Denzel,Felix,Nils,Albin,Filip,Hugo,Linus",
            "Lindqvist,Johansson,Eriksson,Nilsson,Andersson,Karlsson,Larsson,Persson,Svensson,Gustafsson,Pettersson,Jonsson,Lindberg,Lindstrom,Axelsson,Bergstrom,Lundgren,Lundqvist,Berglund,Sandberg,Forsberg,Sjoberg,Wallin,Engstrom,Holm,Nystrom");
        Add("Norway", "Magnus,Henrik,Emil,Oliver,William,Noah,Jonas,Sander,Kristian,Mathias,Tobias,Sondre,Eirik,Havard,Lars,Ole,Fredrik,Andreas,Markus,Sindre,Torstein,Chris",
            "Hansen,Larsen,Olsen,Johansen,Andersen,Nilsen,Kristiansen,Jensen,Karlsen,Johnsen,Pettersen,Eriksen,Berg,Haugen,Hagen,Johannessen,Andreassen,Jacobsen,Dahl,Halvorsen,Lund,Solberg,Moen,Strand");
        Add("Denmark", "Magnus,Oliver,William,Emil,Lucas,Noah,Mikkel,Rasmus,Mads,Frederik,Christian,Gabriel,Kevin,Jacob,Anders,Mathias,Nikolaj,Tobias,Asbjorn,Malthe,Sebastian,Esben",
            "Nielsen,Jensen,Pedersen,Hansen,Larsen,Andersen,Christensen,Sorensen,Rasmussen,Jorgensen,Petersen,Madsen,Kristensen,Olsen,Thomsen,Christiansen,Poulsen,Johansen,Moller,Mortensen,Knudsen,Iversen,Lundberg,Bech");
        // Eastern Europe
        Copy("Lithuania", "lithuania");
        Copy("Latvia", "latvia");
        Add("Estonia", "Kristjan,Martin,Sander,Rait,Kaspar,Marten,Siim,Henri,Kaarel,Janari,Kristian,Rauno,Mihkel,Hugo,Artur,Sten,Joonas,Matthias,Leemet,Erik,Karl,Tanel,Gregor,Oliver",
            "Tamm,Saar,Sepp,Kask,Ilves,Lepik,Kuusk,Mets,Koppel,Vaher,Rebane,Magi,Kukk,Parn,Oja,Raud,Kallas,Luik,Koiv,Lohmus,Teder,Toom,Kivi,Pold,Laas,Sild,Rand,Uibo");
        Add("Belarus", "Maksim,Artem,Yuri,Pavel,Andrei,Dmitry,Aliaksandr,Ihar,Siarhei,Vitali,Kiryl,Mikita,Uladzislau,Anton,Yahor,Ivan,Raman,Aleh,Mikalai,Hleb",
            "Novik,Kovalchuk,Kozlov,Zhukov,Ivanou,Kazlou,Navitski,Marozau,Kavaliou,Baranau,Savitski,Klimovich,Zhuk,Karpovich,Melnik,Vasilevich,Hrynkevich,Lukashevich,Dubovik,Shpakouski,Hrintsevich,Bandarenka");
        Add("Kazakhstan", "Nurlan,Alibek,Arman,Daniyar,Yerlan,Ruslan,Askar,Timur,Dauren,Sanzhar,Rustam,Aidos,Marat,Anton,Vitaliy,Maxim,Olzhas,Bekzat,Miras,Azamat,Nikolay,Robert",
            "Abenov,Nurpeisov,Seitkali,Omarov,Zhumabekov,Akhmetov,Ospanov,Suleimenov,Kim,Iskakov,Yergaliyev,Aitkali,Bykov,Sadykov,Ibragimov,Kassymov,Zhanabayev,Murzagaliyev,Kuanov,Tulegenov,Bazhin,Marchuk");
        Add("Ukraine", "Sviatoslav,Oleksandr,Bohdan,Artem,Dmytro,Andriy,Volodymyr,Ivan,Illya,Maksym,Denys,Viacheslav,Vitaliy,Yevhen,Taras,Mykola,Serhiy,Pavlo,Roman,Oleh,Issuf,Vladyslav",
            "Shevchenko,Kovalenko,Melnyk,Bondarenko,Tkachenko,Kravchenko,Boyko,Oliynyk,Lysenko,Marchenko,Rudenko,Savchenko,Petrenko,Moroz,Kovalchuk,Ponomarenko,Tkachuk,Klymenko,Pavlenko,Sydorenko,Bilenko,Hrytsenko,Lypovyy");
        Add("Russia", "Alexey,Dmitri,Sergei,Andrei,Nikita,Ivan,Mikhail,Artem,Vitaly,Egor,Pavel,Roman,Maxim,Anton,Kirill,Denis,Yegor,Timofey,Vladislav,Ilya,Semyon,Evgeny",
            "Ivanov,Petrov,Smirnov,Kuznetsov,Popov,Sokolov,Volkov,Fedorov,Morozov,Orlov,Lebedev,Novikov,Mikhailov,Pavlov,Semenov,Golubev,Vinogradov,Bogdanov,Vorobyov,Zaitsev,Egorov,Solovyov,Vasiliev,Belov");
        Add("Georgia", "Tornike,Giorgi,Levan,Sandro,Goga,Duda,Zaza,Nika,Luka,Beka,Irakli,Davit,Lasha,Rati,Merab,Otar,Ilia,Vakhtang,Mikheil,Kakhaber,Revaz,Archil",
            "Beridze,Kapanadze,Gelashvili,Giorgadze,Lomidze,Tsiklauri,Bolkvadze,Khutsishvili,Maisuradze,Shavadze,Abashidze,Nozadze,Chikovani,Gogoladze,Burduli,Jishkariani,Meladze,Sanadze,Tevzadze,Londaridze");
        Add("Poland", "Mateusz,Jakub,Michal,Tomasz,Kamil,Piotr,Krzysztof,Pawel,Marcin,Bartosz,Dawid,Szymon,Filip,Wojciech,Lukasz,Adam,Aleksander,Igor,Damian,Przemyslaw,Maciej,Andrzej,Dominik,Olek",
            "Nowak,Kowalski,Wisniewski,Wojcik,Kaminski,Zielinski,Lewandowski,Wozniak,Kozlowski,Jankowski,Mazur,Kwiatkowski,Krawczyk,Piotrowski,Grabowski,Nowakowski,Pawlowski,Michalski,Adamczyk,Dudek,Zajac,Wieczorek,Jablonski,Majewski,Olszewski,Jaworski,Malinowski,Stepien,Gorski,Sikora");
        Add("Czechia", "Ondrej,Jan,Lukas,Petr,Adam,Martin,David,Tomas,Vojtech,Matej,Jiri,Pavel,Patrik,Dominik,Radek,Jakub,Vit,Jaromir,Filip,Krystof,Marek,Richard,Viktor,Michal",
            "Novak,Svoboda,Dvorak,Cerny,Prochazka,Novotny,Vesely,Horak,Nemec,Pokorny,Marek,Pospisil,Hajek,Jelinek,Kral,Ruzicka,Benes,Fiala,Sedlacek,Dolezal,Zeman,Kolar,Navratil,Cermak,Urban,Vanek,Kriz,Kopecky");
        // The Balkans
        Add("Slovenia", "Jaka,Klemen,Ziga,Luka,Nik,Rok,Tilen,Miha,Matej,Gregor,Aleksej,Vlatko,Zoran,Edo,Jan,Blaz,Jurij,Alen,Anze,Urban,Domen,Gasper",
            "Kranjc,Zupan,Hrovat,Novak,Kos,Golob,Mlakar,Bizjak,Vidmar,Horvat,Zupancic,Potocnik,Kovacic,Turk,Kralj,Korosec,Rozman,Oblak,Kotnik,Pecnik,Hribar,Zajc,Jerman,Kavcic");
        Add("Croatia", "Ante,Dario,Ivan,Mario,Luka,Josip,Matej,Tomislav,Kresimir,Domagoj,Filip,Roko,Karlo,Jaksa,Miro,Toni,Dominik,Marko,Mate,Pavle,Zvonimir,Boris",
            "Horvat,Kovacic,Babic,Maric,Juric,Simunovic,Pavlovic,Knezevic,Vukovic,Matic,Tomic,Kovac,Peric,Jukic,Blazevic,Grgic,Bosnjak,Barisic,Lovric,Perkovic,Filipovic,Rukavina,Katic,Brkic");
        Copy("Serbia", "serbia");
        Copy("Montenegro", "serbia");
        Add("Bosnia and Herzegovina", "Jusuf,Dzanan,Edin,Nedim,Mirza,Emir,Amar,Aleksandar,Kenan,Ajdin,Adin,Sani,Miralem,Haris,Dino,Nikola,Marko,Zoran,Elmedin,Tarik,Damir,Armin",
            "Hodzic,Hadzic,Begic,Delic,Halilovic,Kovacevic,Petrovic,Ibrahimovic,Mehmedovic,Suljic,Omerovic,Salihovic,Markovic,Jovanovic,Mujkic,Softic,Alic,Basic,Selimovic,Kovacic,Djokic,Osmanovic,Ahmetovic,Music");
        // South America and South Asia
        Add("Brazil", "Leandro,Bruno,Raul,Gabriel,Lucas,Marcelo,Rafael,Thiago,Felipe,Rodrigo,Leonardo,Caio,Vitor,Guilherme,Henrique,Yago,Gui,Georginho,Cristiano,Alexandre,Matheus,Joao,Pedro,Gustavo,Tiago,Danilo",
            "Silva,Pereira,Souza,Costa,Santos,Oliveira,Lima,Ferreira,Almeida,Ribeiro,Carvalho,Alves,Gomes,Martins,Rocha,Barbosa,Araujo,Cardoso,Teixeira,Moreira,Correia,Nascimento,Mendes,Freitas,Barros,Pinto,Moura,Cavalcanti,Dias,Campos");
        foreach (var plate in new[] { "Argentina", "Uruguay" })
            Add(plate, "Facundo,Nicolas,Tomas,Luis,Mateo,Diego,Santiago,Joaquin,Agustin,Matias,Federico,Lucas,Franco,Ignacio,Martin,Juan,Pablo,Andres,Sebastian,Lautaro,Emiliano,Nahuel,Bruno,Gonzalo,Maximo,Jayson,Esteban,Ramiro,Leandro",
                "Gomez,Diaz,Alvarez,Acosta,Benitez,Medina,Herrera,Sosa,Fernandez,Lopez,Martinez,Rodriguez,Gonzalez,Romero,Sanchez,Ramirez,Torres,Flores,Rojas,Ruiz,Castro,Vega,Molina,Morales,Suarez,Ortiz,Paz,Rios,Cabrera,Ferreyra,Godoy,Peralta,Ledesma,Quiroga,Aguirre,Bianchi,Olivera,Pereyra");
        Add("India", "Amjyot,Satnam,Vishesh,Arvind,Princepal,Sahaj,Rohan,Arjun,Rahul,Vikram,Karan,Aditya,Siddharth,Harpreet,Gurpreet,Jaspreet,Pranav,Aravind,Muin,Akash,Yadwinder,Palpreet",
            "Singh,Verma,Sharma,Kumar,Patel,Bhullar,Sekhon,Gill,Rana,Gupta,Reddy,Nair,Mehta,Joshi,Malhotra,Chopra,Sandhu,Grewal,Dhillon,Iyer,Menon,Rao,Yadav,Pillai");
        Add("Pakistan", "Imran,Ali,Bilal,Usman,Hamza,Ahmed,Hassan,Zain,Umar,Faisal,Kashif,Shahid,Asad,Saad,Fahad,Junaid,Adnan,Waqas,Talha,Danish",
            "Khan,Ahmed,Malik,Butt,Chaudhry,Sheikh,Qureshi,Iqbal,Hussain,Raza,Mirza,Akhtar,Bhatti,Awan,Siddiqui,Javed,Aslam,Rehman,Shah,Baig,Dar,Mahmood");
        Add("Netherlands", "Thijs,Bram,Lars,Sem,Ruben,Daan,Luuk,Milan,Stijn,Tim,Niels,Bas,Pieter,Joris,Worthy,Yannick,Jito,Sander,Jesse,Koen,Olaf,Roeland,Keye,Emmanuel",
            "de Jong,Jansen,Visser,Smit,Mulder,de Vries,Bakker,Bos,Vos,Meijer,van Dijk,de Boer,van den Berg,Dekker,Brouwer,Hendriks,de Groot,Peters,van Leeuwen,Kok,van der Meer,Kuiper,Postma,Schouten,Hoekstra,Dijkstra");
        Add("Belgium", "Wout,Jelle,Kevin,Maxime,Arnaud,Elias,Mathis,Jonas,Robbe,Ruben,Pierre-Antoine,Sam,Emmanuel,Hans,Joppe,Loic,Simon,Thomas,Niels,Siebe,Vincent,Alexandre,Manu,Jens",
            "Peeters,Janssens,Maes,Claes,Willems,Dubois,Lambert,Jacobs,Mertens,Wouters,Goossens,Vermeulen,Desmet,De Smet,Hermans,Michiels,De Clercq,Van Damme,Leroy,Dupont,Martens,Lemmens,Van den Bossche,Declercq,Simon,Segers");
        // Austria shared Germany's list and the same few surnames (three Werners in one twelve).
        Add("Austria", "Jakob,Lukas,Florian,Sebastian,Tobias,Fabian,Felix,Paul,Maximilian,Thomas,Rasid,Enis,Bogic,Timo,Erol,Marvin,Christoph,Stefan,Matthias,Dominik,Simon,Raphael,Moritz,Elias,Johannes",
            "Gruber,Huber,Bauer,Wagner,Muller,Pichler,Steiner,Moser,Mayer,Hofer,Leitner,Berger,Fuchs,Eder,Fischer,Schmid,Winkler,Weber,Schwarz,Maier,Schneider,Reiter,Mayr,Wimmer,Egger,Brunner,Lang,Baumgartner,Auer,Binder,Lechner,Wolf,Wallner,Aigner,Ebner,Koller,Lehner,Haas,Schuster,Heilig");
        return d;
    }
}
