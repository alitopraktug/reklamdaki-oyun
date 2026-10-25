// App Tracking Transparency köprüsü (AttBridge.cs). iOS 14 öncesinde izin gerekmez, "izin verildi" sayılır.
#import <Foundation/Foundation.h>
#import <AppTrackingTransparency/AppTrackingTransparency.h>

extern void UnitySendMessage(const char* obj, const char* method, const char* msg);

extern "C" {

int _RO_ATT_Status()
{
    if (@available(iOS 14, *)) return (int)[ATTrackingManager trackingAuthorizationStatus];
    return 3;
}

void _RO_ATT_Request(const char* gameObject, const char* method)
{
    NSString* go = [NSString stringWithUTF8String:gameObject];
    NSString* m = [NSString stringWithUTF8String:method];
    if (@available(iOS 14, *))
    {
        [ATTrackingManager requestTrackingAuthorizationWithCompletionHandler:^(ATTrackingManagerAuthorizationStatus status) {
            NSString* s = [NSString stringWithFormat:@"%d", (int)status];
            dispatch_async(dispatch_get_main_queue(), ^{
                UnitySendMessage([go UTF8String], [m UTF8String], [s UTF8String]);
            });
        }];
    }
    else
    {
        UnitySendMessage([go UTF8String], [m UTF8String], "3");
    }
}

}
