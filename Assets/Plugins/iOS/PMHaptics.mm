#import <UIKit/UIKit.h>

// Called from PlayMates.Haptics (C#). 0 light, 1 medium, 2 heavy, 3 error.
extern "C" void PMHaptic(int style)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        if (style == 3) {
            UINotificationFeedbackGenerator *g = [[UINotificationFeedbackGenerator alloc] init];
            [g notificationOccurred:UINotificationFeedbackTypeError];
            return;
        }
        UIImpactFeedbackStyle s = style == 0 ? UIImpactFeedbackStyleLight
                                : style == 1 ? UIImpactFeedbackStyleMedium
                                             : UIImpactFeedbackStyleHeavy;
        UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
        [g impactOccurred];
    });
}
