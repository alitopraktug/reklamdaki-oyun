// iCloud anahtar-değer deposu (NSUbiquitousKeyValueStore) için C köprüsü.
// C# tarafı: Assets/Scripts/Core/CloudSave.cs → ICloudStoreIos.
// Xcode'da iCloud > Key-value storage yetkisi gerekir; Assets/Editor/IosCloudPostProcess.cs bunu derlemede ekler.
#import <Foundation/Foundation.h>

static NSString* ROStr(const char* s) { return s ? [NSString stringWithUTF8String:s] : @""; }

extern "C" {

bool _RO_KVS_Available()
{
    // iCloud'a giriş yapılmamışsa ubiquityIdentityToken nil döner; o zaman yalnızca yerel kayıt kullanılır.
    return [[NSFileManager defaultManager] ubiquityIdentityToken] != nil;
}

void _RO_KVS_Set(const char* key, const char* value)
{
    NSUbiquitousKeyValueStore* store = [NSUbiquitousKeyValueStore defaultStore];
    [store setString:ROStr(value) forKey:ROStr(key)];
    [store synchronize];
}

char* _RO_KVS_Get(const char* key)
{
    NSUbiquitousKeyValueStore* store = [NSUbiquitousKeyValueStore defaultStore];
    [store synchronize];
    NSString* v = [store stringForKey:ROStr(key)];
    if (v == nil) return NULL;
    const char* utf8 = [v UTF8String];
    // Unity dönen diziyi free() ile serbest bırakır; bu yüzden malloc ile kopyalanır.
    char* copy = (char*)malloc(strlen(utf8) + 1);
    strcpy(copy, utf8);
    return copy;
}

}
