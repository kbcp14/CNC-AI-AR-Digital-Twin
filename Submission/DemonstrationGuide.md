# Six-minute demonstration guide

Prepare the desktop CNC scene and a fully charged supported phone. Test AR before presenting and keep the editor preview ready.

| Time | Action and narration |
| --- | --- |
| 0:00–0:40 | State the problem. “Different CNC faults can produce overlapping sensor symptoms. Our educational simulation lets us reproduce those conditions and evaluate how a trained model responds.” |
| 0:40–1:25 | Start desktop machining. Identify the X, Y, and Z axes, spindle and cycle counter. Point to actual and commanded RPM. |
| 1:25–2:05 | Show the live sensor cards and switch the chart to vibration. Identify the 60-second history and the rule-based thresholds. |
| 2:05–3:00 | Inject bearing degradation. Identify the injected truth immediately and wait for actual model output as the signal ramps. Point to the bearing housing highlight and educational inspection guidance. Mention the warm-up and stabilization cadence. |
| 3:00–3:40 | Explain the 30-second warning target and how an event requires four consecutive critical readings. The demo does not guarantee a live warning. Use the saved held-out warning timeline as research evidence if needed. |
| 3:40–4:50 | On the phone, scan a horizontal surface, tap to place, walk around, pinch and twist, then run the mill. Show a sensor label and the AI and Guidance tabs. |
| 4:50–5:20 | Clear the fault or reset. Demonstrate Emergency, try Start while latched, then Reset. |
| 5:20–6:00 | State 96.01% held-out diagnosis accuracy and four of five warning events. Explain the synthetic-data scope, small held-out session count and physical-device status. |

## Desktop fallback

Say “This is the Unity simulation preview.” Open the AR scene in Play Mode, place the machine on the preview surface, and use the preview controls to tour placement and diagnosis. If preview setup is unavailable, continue with the desktop machine and show the existing preview captures. Describe the native tracking workflow separately. If the live classifier produces a different class than the injected truth, keep both on screen and explain the difference.
