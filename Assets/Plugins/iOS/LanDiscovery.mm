#import <Foundation/Foundation.h>
#include <arpa/inet.h>
#include <netinet/in.h>
#include <stdlib.h>
#include <string.h>

#if !__has_feature(objc_arc)
#error "LanDiscovery.mm expects ARC (Unity's Xcode project turns it on)."
#endif

// Bonjour for Wi-Fi games, called from PlayMates.Net.Discovery (C#).
// The host advertises "_huddleup._tcp" with a TXT record like "players=2/4;v=1;n=Dad";
// joiners browse, resolve each game (5 s timeout) and read back its IPv4 address and TXT.
// All NSNetService work happens on the main thread, which has the run loop Bonjour needs.

static NSString *const kHUType = @"_huddleup._tcp.";
static NSString *const kHUDomain = @"local.";

static void HUOnMain(dispatch_block_t block)
{
    if ([NSThread isMainThread]) block();
    else dispatch_async(dispatch_get_main_queue(), block);
}

@interface HUDiscovery : NSObject <NSNetServiceDelegate, NSNetServiceBrowserDelegate>
@property (nonatomic, strong) NSNetService *advert;
@property (nonatomic, strong) NSNetServiceBrowser *browser;
@property (nonatomic, strong) NSMutableDictionary<NSString *, NSNetService *> *services; // found, by name
@property (nonatomic, strong) NSMutableDictionary<NSString *, NSDictionary *> *found;     // resolved, by name
@property (nonatomic, strong) NSMutableDictionary<NSString *, NSNumber *> *failures;     // failed resolves in a row, by name
@end

@implementation HUDiscovery

+ (instancetype)shared
{
    static HUDiscovery *s;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ s = [[HUDiscovery alloc] init]; });
    return s;
}

- (instancetype)init
{
    if ((self = [super init])) {
        _services = [NSMutableDictionary dictionary];
        _found = [NSMutableDictionary dictionary];
        _failures = [NSMutableDictionary dictionary];
    }
    return self;
}

// "players=2/4;v=1;n=Dad" -> TXT record data.
static NSData *HUTxtData(NSString *txt)
{
    NSMutableDictionary<NSString *, NSData *> *dict = [NSMutableDictionary dictionary];
    for (NSString *pair in [txt componentsSeparatedByString:@";"]) {
        NSRange eq = [pair rangeOfString:@"="];
        if (eq.location == NSNotFound || eq.location == 0) continue;
        NSString *key = [pair substringToIndex:eq.location];
        NSString *val = [pair substringFromIndex:eq.location + 1];
        dict[key] = [val dataUsingEncoding:NSUTF8StringEncoding];
    }
    return [NSNetService dataFromTXTRecordDictionary:dict];
}

// TXT record data -> "players=2/4;v=1;n=Dad" (key order may differ; the C# side doesn't mind).
static NSString *HUTxtString(NSData *data)
{
    if (data.length == 0) return @"";
    NSDictionary *dict = [NSNetService dictionaryFromTXTRecordData:data];
    NSMutableArray<NSString *> *pairs = [NSMutableArray array];
    for (id key in dict) {
        if (![key isKindOfClass:[NSString class]]) continue;
        id raw = dict[key];
        NSString *val = [raw isKindOfClass:[NSData class]]
            ? [[NSString alloc] initWithData:raw encoding:NSUTF8StringEncoding] : nil;
        [pairs addObject:[NSString stringWithFormat:@"%@=%@", key, val ?: @""]];
    }
    return [pairs componentsJoinedByString:@";"];
}

static NSString *HUIPv4(NSArray<NSData *> *addresses)
{
    for (NSData *a in addresses) {
        if (a.length < sizeof(struct sockaddr_in)) continue;
        const struct sockaddr_in *sin = (const struct sockaddr_in *)a.bytes;
        if (sin->sin_family != AF_INET) continue;
        char buf[INET_ADDRSTRLEN];
        if (inet_ntop(AF_INET, &sin->sin_addr, buf, sizeof buf)) return [NSString stringWithUTF8String:buf];
    }
    return nil;
}

- (void)advertise:(NSString *)name port:(int)port txt:(NSString *)txt
{
    // Same game, new player count: just swap the TXT so joiners' lists don't flicker.
    if (self.advert && [self.advert.name isEqualToString:name] && self.advert.port == port) {
        [self.advert setTXTRecordData:HUTxtData(txt)];
        return;
    }
    [self stopAdvertise];
    NSNetService *svc = [[NSNetService alloc] initWithDomain:kHUDomain type:kHUType name:name port:port];
    [svc setTXTRecordData:HUTxtData(txt)];
    svc.delegate = self;
    [svc publish];
    self.advert = svc;
}

- (void)stopAdvertise
{
    if (!self.advert) return;
    self.advert.delegate = nil;
    [self.advert stop];
    self.advert = nil;
}

- (void)browseStart
{
    [self browseStop];
    NSNetServiceBrowser *b = [[NSNetServiceBrowser alloc] init];
    b.delegate = self;
    self.browser = b;
    [b searchForServicesOfType:kHUType inDomain:kHUDomain];
}

- (void)browseStop
{
    if (self.browser) {
        self.browser.delegate = nil;
        [self.browser stop];
        self.browser = nil;
    }
    for (NSNetService *s in self.services.allValues) {
        s.delegate = nil;
        [s stopMonitoring];
        [s stop];
    }
    [self.services removeAllObjects];
    [self.failures removeAllObjects];
    @synchronized (self.found) { [self.found removeAllObjects]; }
}

- (void)record:(NSNetService *)s
{
    NSString *ip = HUIPv4(s.addresses);
    if (!ip) return;
    NSDictionary *entry = @{ @"name": s.name ?: @"", @"ip": ip, @"port": @(s.port),
                             @"txt": HUTxtString(s.TXTRecordData) };
    @synchronized (self.found) { self.found[s.name] = entry; }
}

- (NSString *)json
{
    NSArray *list;
    @synchronized (self.found) { list = self.found.allValues; }
    NSData *data = [NSJSONSerialization dataWithJSONObject:list options:0 error:nil];
    if (!data) return @"[]";
    return [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding] ?: @"[]";
}

#pragma mark NSNetServiceBrowserDelegate

- (void)netServiceBrowser:(NSNetServiceBrowser *)browser didFindService:(NSNetService *)service moreComing:(BOOL)moreComing
{
    NSNetService *old = self.services[service.name];
    if (old) { old.delegate = nil; [old stopMonitoring]; [old stop]; }
    self.services[service.name] = service;
    [self.failures removeObjectForKey:service.name];
    service.delegate = self;
    [service resolveWithTimeout:5.0];
}

- (void)netServiceBrowser:(NSNetServiceBrowser *)browser didRemoveService:(NSNetService *)service moreComing:(BOOL)moreComing
{
    NSNetService *s = self.services[service.name];
    if (s) { s.delegate = nil; [s stopMonitoring]; [s stop]; }
    [self.services removeObjectForKey:service.name];
    [self.failures removeObjectForKey:service.name];
    @synchronized (self.found) { [self.found removeObjectForKey:service.name]; }
}

- (void)netServiceBrowser:(NSNetServiceBrowser *)browser didNotSearch:(NSDictionary<NSString *, NSNumber *> *)errorDict
{
    NSLog(@"[LanDiscovery] browse failed: %@", errorDict);
}

#pragma mark NSNetServiceDelegate

- (void)netServiceDidResolveAddress:(NSNetService *)sender
{
    if (self.services[sender.name] != sender) return;
    [self.failures removeObjectForKey:sender.name];
    [self record:sender];
    // Keep watching the TXT so the player count stays fresh.
    [sender startMonitoring];
}

- (void)netService:(NSNetService *)sender didNotResolve:(NSDictionary<NSString *, NSNumber *> *)errorDict
{
    // A busy Wi-Fi or the first-launch Local Network prompt can make a resolve fail. The browser won't
    // report this service again unless it's lost and re-found, so keep it and try again, backing off
    // 1, 2, 4, 8, 16, then every 30 s. Only didRemoveService (or browseStop) forgets it.
    if (self.services[sender.name] != sender) return;
    NSString *name = sender.name;
    int fails = self.failures[name].intValue + 1;
    self.failures[name] = @(fails);
    double delay = MIN(30.0, (double)(1 << MIN(fails - 1, 5)));
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(delay * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
        if (!self.browser || self.services[name] != sender) return;   // stopped, lost or replaced meanwhile
        [sender resolveWithTimeout:5.0];
    });
}

- (void)netService:(NSNetService *)sender didUpdateTXTRecordData:(NSData *)data
{
    if (self.services[sender.name] == sender) [self record:sender];
}

- (void)netService:(NSNetService *)sender didNotPublish:(NSDictionary<NSString *, NSNumber *> *)errorDict
{
    NSLog(@"[LanDiscovery] advertise failed: %@", errorDict);
}

@end

static NSString *HUStr(const char *s)
{
    return s ? ([NSString stringWithUTF8String:s] ?: @"") : @"";
}

extern "C" void hu_advertise(const char *name, int port, const char *txt)
{
    // Copy the strings now: the C# marshaller frees them when this call returns.
    NSString *n = HUStr(name), *t = HUStr(txt);
    HUOnMain(^{ [[HUDiscovery shared] advertise:n port:port txt:t]; });
}

extern "C" void hu_stop_advertise()
{
    HUOnMain(^{ [[HUDiscovery shared] stopAdvertise]; });
}

extern "C" void hu_browse_start()
{
    HUOnMain(^{ [[HUDiscovery shared] browseStart]; });
}

extern "C" void hu_browse_stop()
{
    HUOnMain(^{ [[HUDiscovery shared] browseStop]; });
}

// Returns a malloc'd UTF-8 JSON array [{"name","ip","port","txt"}]; free it with hu_free.
extern "C" const char *hu_browse_json()
{
    return strdup([[HUDiscovery shared] json].UTF8String ?: "[]");
}

extern "C" void hu_free(char *p)
{
    free(p);
}
