# NotPipeWP

**Unofficial port of the lightweight YouTube client [notPipe](https://github.com/gohoski/notPipe) for Windows Phone 8.1 and Windows 10 Mobile.**

> **Credits & Original Project**  
> All core logic, request randomization, and client behavior are based on the original **[notPipe](https://github.com/gohoski/notpipe)** for Android (v0.3.0) created by **[gohoski](https://github.com/gohoski)** (App Data 174). Huge thanks to the original author for keeping the project open-source and welcoming this port!

---

## Features

* **Works out of the box (No API keys required):** Unlike most modern WP YouTube clients, you don't need to register a Google Cloud project or generate YouTube Data API v3 keys. Just install and watch.
* **Native Metro / Modern UI:** Built with classic Windows Phone aesthetics (`Pivot` navigation, native typography, `ApplicationBar`, and Live Tile).
* **Smooth Playback up to 480p:** Uses the native `MediaElement` for hardware-accelerated video and audio playback without heavy dependencies.
* **Lightweight & Optimized:** Tested on real hardware (**Microsoft Lumia 640**, Snapdragon 400, 1 GB RAM) with low memory footprint.
* **Wide Compatibility:** Packaged as a `.xap` (Windows Phone 8.1 Silverlight), making it compatible with both **Windows Phone 8.1** and **Windows 10 Mobile**.

## Screenshots

<img width="4284" height="5712" alt="IMG_1793" src="https://github.com/user-attachments/assets/98eccd8e-8e9e-4b52-a245-b886b5511c1d" />
<img width="4284" height="5712" alt="IMG_1784" src="https://github.com/user-attachments/assets/76c0e63e-4e7d-43e4-be9d-96c7d87c1d80" />
<img width="4284" height="5712" alt="IMG_1783" src="https://github.com/user-attachments/assets/f521e551-5390-479a-acd7-f76b0c0123c1" />
<img width="4284" height="5712" alt="IMG_1782" src="https://github.com/user-attachments/assets/eeb65380-d07e-40b6-94a9-480e1aa801e1" />

## Installation

Since **NotPipeWP** is distributed as a `.xap` package, your device needs to be unlocked for sideloading:

1. Download the latest `NotPipeWP.xap` from the **[Releases](../../releases)** page.
2. **For Windows Phone 8.1:** Ensure your phone is developer-unlocked with root access (via *Windows Phone SDK 8.1* or *WP Internals*) and deploy the `.xap` using *Windows Phone Application Deployment* on PC or *XAP Deployer* on the device. (The best choice is CMD Injector W8 with Pacman)
3. **For Windows 10 Mobile:** Enable **Developer Mode** in *Settings -> Update & security -> For developers*, then install the `.xap` using *W.U.T. (Windows Universal Tool)*, *XAP Deployer*, or via PC deployment tools.

## Known Limitations (Alpha / Early Port)

* **Occasional "Source blocked" error:** Due to YouTube's anti-bot filters on direct streams, playback may occasionally fail on the first tap. Simply tap the video again to reload the stream.
* **Startup buffering:** Initial video loading may take a few seconds on older Wi-Fi modules (2.4 GHz) or slower connections.
* **Theme:** Currently uses the dark Metro theme.

## License

This unofficial port is released into the public domain under the **[CC0 1.0 Universal](LICENSE)** or The Unlicens license (compatible with the original project's **WTFPL** license). Feel free to use, modify, and distribute the code without restrictions.
