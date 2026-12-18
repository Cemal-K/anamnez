namespace Anamnez.Web.Domain.Constants;

// Formlarda geçersiz veya anlamsız metin girişini önlemek için sabit listeler.
public static class PetCatalog
{
    public const string PhonePattern = @"^\s*0[2-5]\d{2}[\s-]?\d{3}[\s-]?\d{2}[\s-]?\d{2}\s*$";
    public const string PersonNamePattern = @"^\s*[a-zA-ZçğıöşüÇĞİÖŞÜ]{2,}(\s+[a-zA-ZçğıöşüÇĞİÖŞÜ]{2,})+\s*$";
    public const string PetNamePattern = @"^\s*[a-zA-ZçğıöşüÇĞİÖŞÜ][a-zA-ZçğıöşüÇĞİÖŞÜ\s'-]*[a-zA-ZçğıöşüÇĞİÖŞÜ]\s*$";
    public const string SpecialtiesPattern = @"^\s*(?=.*[a-zA-ZçğıöşüÇĞİÖŞÜ])[a-zA-ZçğıöşüÇĞİÖŞÜ,\s.-]{3,250}\s*$";

    public static readonly IReadOnlyDictionary<string, string[]> BreedsBySpecies = new Dictionary<string, string[]>
    {
        ["Kedi"] = ["Tekir", "Van Kedisi", "Van Kedisi Melezi", "Ankara Kedisi", "British Shorthair", "Scottish Fold", "Siyam", "İran Kedisi", "Sarman", "Melez"],
        ["Köpek"] = ["Golden Retriever", "Labrador Retriever", "Alman Çoban Köpeği", "Kangal", "Terrier", "Poodle", "Husky", "Cocker Spaniel", "Pomeranian", "Melez"],
        ["Kuş"] = ["Muhabbet Kuşu", "Sultan Papağanı", "Kanarya", "Sevda Papağanı", "Cennet Papağanı", "Diğer"],
        ["Tavşan"] = ["Hollanda Lop", "Ankara Tavşanı", "Aslanbaş", "Cüce Tavşan", "Melez"],
        ["Hamster"] = ["Suriye Hamsterı", "Cüce Rus Hamsterı", "Roborovski"],
        ["Kaplumbağa"] = ["Kırmızı Yanaklı Su Kaplumbağası", "Kara Kaplumbağası"]
    };

    public static readonly string[] ServiceCategories =
        ["Muayene", "Aşı", "Cerrahi", "Bakım", "Laboratuvar", "Acil"];

    public static readonly string[] VetTitles =
        ["Vet. Hekim", "Uzm. Vet. Hekim", "Op. Vet. Hekim", "Dr. Vet. Hekim", "Prof. Dr. Vet. Hekim"];

    public static readonly string[] CommonVaccines =
        ["Kuduz Aşısı", "Üçlü Karma Aşı (FVRCP)", "Beşli Karma Aşı", "Lösemi Aşısı", "Bronşin Aşısı", "İç-Dış Parazit Uygulaması", "Kuş Koruyucu Aşısı"];

    public static bool IsValidBreed(string? species, string? breed) =>
        !string.IsNullOrWhiteSpace(species)
        && !string.IsNullOrWhiteSpace(breed)
        && BreedsBySpecies.TryGetValue(species.Trim(), out var breeds)
        && breeds.Contains(breed.Trim());
}
