// Paylaşım menüsü (UIActivityViewController): sonuç kartı görseli + metin. ShareCard.cs çağırır.
#import <UIKit/UIKit.h>

extern UIViewController* UnityGetGLViewController();

extern "C" void RO_Share(const char* path, const char* text)
{
    NSString* p = path ? [NSString stringWithUTF8String:path] : nil;
    NSString* t = text ? [NSString stringWithUTF8String:text] : @"";
    NSMutableArray* items = [NSMutableArray arrayWithObject:t];
    UIImage* img = p ? [UIImage imageWithContentsOfFile:p] : nil;
    if (img) [items addObject:img];
    UIActivityViewController* vc = [[UIActivityViewController alloc] initWithActivityItems:items applicationActivities:nil];
    UIViewController* root = UnityGetGLViewController();
    // iPad'de açılır pencere bir kaynağa bağlanmalı
    vc.popoverPresentationController.sourceView = root.view;
    vc.popoverPresentationController.sourceRect = CGRectMake(root.view.bounds.size.width / 2, root.view.bounds.size.height / 2, 1, 1);
    [root presentViewController:vc animated:YES completion:nil];
}
