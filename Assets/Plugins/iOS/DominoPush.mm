#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <UserNotifications/UserNotifications.h>
#import <objc/runtime.h>
#include <stdlib.h>
#include <string.h>

typedef void (*DominoDidRegisterIMP)(id, SEL, UIApplication *, NSData *);

static NSObject *sDominoPushLock = nil;
static NSString *sDominoDeviceTokenHex = nil;
static DominoDidRegisterIMP sOriginalDidRegisterIMP = NULL;
static BOOL sDominoPushHookInstalled = NO;

@interface DominoPushNotificationDelegate : NSObject <UNUserNotificationCenterDelegate>
@end

@implementation DominoPushNotificationDelegate

- (void)userNotificationCenter:(UNUserNotificationCenter *)center
       willPresentNotification:(UNNotification *)notification
         withCompletionHandler:(void (^)(UNNotificationPresentationOptions options))completionHandler
{
    if (@available(iOS 14.0, *))
    {
        completionHandler(UNNotificationPresentationOptionBanner |
                          UNNotificationPresentationOptionList |
                          UNNotificationPresentationOptionSound |
                          UNNotificationPresentationOptionBadge);
    }
    else
    {
        completionHandler(UNNotificationPresentationOptionAlert |
                          UNNotificationPresentationOptionSound |
                          UNNotificationPresentationOptionBadge);
    }
}

@end

static DominoPushNotificationDelegate *sDominoNotificationDelegate = nil;

static void DominoEnsurePushLock(void)
{
    static dispatch_once_t onceToken;
    dispatch_once(&onceToken, ^{
        sDominoPushLock = [[NSObject alloc] init];
    });
}

static void DominoDidRegisterForRemoteNotifications(id self, SEL _cmd, UIApplication *application, NSData *deviceToken)
{
    DominoEnsurePushLock();
    if (deviceToken && deviceToken.length > 0)
    {
        const unsigned char *bytes = (const unsigned char *)deviceToken.bytes;
        NSUInteger length = deviceToken.length;
        NSMutableString *hex = [NSMutableString stringWithCapacity:length * 2];
        for (NSUInteger i = 0; i < length; i++)
        {
            [hex appendFormat:@"%02x", bytes[i]];
        }
        @synchronized(sDominoPushLock)
        {
            sDominoDeviceTokenHex = [hex copy];
        }
    }

    if (sOriginalDidRegisterIMP != NULL)
    {
        sOriginalDidRegisterIMP(self, _cmd, application, deviceToken);
    }
}

static void DominoInstallPushHook(void)
{
    DominoEnsurePushLock();
    @synchronized(sDominoPushLock)
    {
        if (sDominoPushHookInstalled) return;
        Class appControllerClass = NSClassFromString(@"UnityAppController");
        if (!appControllerClass) return;

        SEL selector = @selector(application:didRegisterForRemoteNotificationsWithDeviceToken:);
        Method existingMethod = class_getInstanceMethod(appControllerClass, selector);
        const char *types = existingMethod ? method_getTypeEncoding(existingMethod) : "v@:@@";
        if (existingMethod)
        {
            sOriginalDidRegisterIMP = (DominoDidRegisterIMP)method_getImplementation(existingMethod);
        }
        class_replaceMethod(appControllerClass, selector, (IMP)DominoDidRegisterForRemoteNotifications, types);
        sDominoPushHookInstalled = YES;
    }
}

@interface DominoPushSwizzler : NSObject
@end

@implementation DominoPushSwizzler

+ (void)load
{
    DominoInstallPushHook();
}

@end

extern "C" void DominoRequestPushPermission()
{
    DominoInstallPushHook();
    dispatch_async(dispatch_get_main_queue(), ^{
        UNUserNotificationCenter *center = [UNUserNotificationCenter currentNotificationCenter];
        if (!sDominoNotificationDelegate)
        {
            sDominoNotificationDelegate = [[DominoPushNotificationDelegate alloc] init];
        }
        center.delegate = sDominoNotificationDelegate;

        UNAuthorizationOptions options =
            UNAuthorizationOptionAlert |
            UNAuthorizationOptionSound |
            UNAuthorizationOptionBadge;

        [center requestAuthorizationWithOptions:options completionHandler:^(BOOL granted, NSError * _Nullable error) {
            if (!granted || error != nil) return;
            dispatch_async(dispatch_get_main_queue(), ^{
                [[UIApplication sharedApplication] registerForRemoteNotifications];
            });
        }];
    });
}

extern "C" const char* DominoGetPushToken()
{
    DominoEnsurePushLock();
    NSString *tokenCopy = nil;
    @synchronized(sDominoPushLock)
    {
        tokenCopy = sDominoDeviceTokenHex;
    }
    if (!tokenCopy || tokenCopy.length == 0) return NULL;
    const char *utf8 = [tokenCopy UTF8String];
    return utf8 ? strdup(utf8) : NULL;
}
