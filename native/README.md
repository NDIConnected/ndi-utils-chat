# NDI native library

Copy **Processing.NDI.Lib.x64.dll** (64-bit NDI SDK runtime) into this folder before building or running NdiChatPoc.

For **NDI 6.3** features (Send/Recv Advertiser, Recv Listener / receiver connect commands), use the **NDI 6.x** runtime from the NDI 6 SDK — older 5.x DLLs will not export those entry points.

The DLL is copied automatically to the build output when present here.

Obtain the library from your [NDI SDK](https://ndi.video/) installation, typically under:

`C:\Program Files\NDI\NDI 6 SDK\Bin\x64\Processing.NDI.Lib.x64.dll`
