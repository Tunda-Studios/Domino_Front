#import <Foundation/Foundation.h>

// Distribution gate only. Backend verification separately authorizes rewards.
extern "C" int DominoHasStoreReceipt()
{
    NSURL *receipt = NSBundle.mainBundle.appStoreReceiptURL;
    if (![receipt.lastPathComponent isEqualToString:@"receipt"]) return 0;
    return [[NSFileManager defaultManager] fileExistsAtPath:receipt.path] ? 1 : 0;
}
