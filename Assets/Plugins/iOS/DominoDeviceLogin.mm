#import <Foundation/Foundation.h>
#import <Security/Security.h>
#include <string.h>

static NSDictionary *loginQuery(const char *name) {
    return @{ (__bridge id)kSecClass: (__bridge id)kSecClassGenericPassword,
              (__bridge id)kSecAttrService: [NSBundle.mainBundle.bundleIdentifier stringByAppendingString:@".DominoLogin"],
              (__bridge id)kSecAttrAccount: [NSString stringWithUTF8String:name] };
}

extern "C" char *DominoReadLogin(const char *name) {
    NSMutableDictionary *query = [loginQuery(name) mutableCopy];
    query[(__bridge id)kSecReturnData] = @YES;
    CFTypeRef result = NULL;
    if (SecItemCopyMatching((__bridge CFDictionaryRef)query, &result) != errSecSuccess) return NULL;
    NSData *data = CFBridgingRelease(result);
    NSString *value = [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding];
    return value ? strdup(value.UTF8String) : NULL;
}

extern "C" int DominoWriteLogin(const char *name, const char *token) {
    NSDictionary *query = loginQuery(name);
    if (!token || !*token) {
        OSStatus status = SecItemDelete((__bridge CFDictionaryRef)query);
        return status == errSecSuccess || status == errSecItemNotFound;
    }
    NSDictionary *attrs = @{ (__bridge id)kSecValueData: [NSData dataWithBytes:token length:strlen(token)],
                             (__bridge id)kSecAttrAccessible: (__bridge id)kSecAttrAccessibleWhenUnlockedThisDeviceOnly };
    OSStatus status = SecItemUpdate((__bridge CFDictionaryRef)query, (__bridge CFDictionaryRef)attrs);
    if (status == errSecItemNotFound) {
        NSMutableDictionary *entry = [query mutableCopy];
        [entry addEntriesFromDictionary:attrs];
        status = SecItemAdd((__bridge CFDictionaryRef)entry, NULL);
    }
    return status == errSecSuccess;
}
