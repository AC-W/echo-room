# Echo Room  /  The Fourth Line

Your sister Mei took the night shift. At dawn they found her headset inside an empty flat. Someone is still answering her calls.

Extract the whole Windows folder, keep the files together, and open EchoRoom.exe. Use headphones at a comfortable volume. Each chapter contains a sudden close-up and a sharp stereo sound. Press **1** to start the story.

## On the line

- Walk with **WASD** and look with the mouse. Speak to send a wave. What you see is the instant each echo touched a surface. A second wave can show how far something has moved.
- Face a device, invitation or door within two metres and press **E**. If your hands are full, use **E** or right-click to put the object down first. Left-click throws it. The mouse wheel and square brackets adjust radio volume.
- Hold **Shift** to walk at a quarter speed. Your steps and voice scans carry a quarter as far. Release it before trying to wake a voice-operated device.
- **Q** gives a private stereo cue. Turn towards it. A lower cue means the target is behind you. Ask again after passing a doorway. Furniture can still block a direct path.
- Hold **H** to see the objective, collected evidence and controls. Tap **J** to replay a clue, then tap again to work backwards through your log to the opening call. The guide and log produce no in-game noise.
- **V** switches to sound only. A focus tone marks an object in reach. **M** toggles the danger score. **F3** displays microphone levels. Minus and equals change sensitivity. Use footsteps, dropped objects and the radio to explore without a microphone.

## Four calls

**1   The House**  
The Tenant has learned Mei’s voice. Start with the wall recorder near the sofa. The study holds a second call. Follow the east wing to the exchange, press **E** and use the number row or keypad. Backspace erases a digit. A wrong number rings out where you stand.

**2   The Meadow**  
Mei used to call you home with a tune. Turn around and wind the porch music box. Find her book beside the pond bench and listen at the three hanging pipes on the water side of the bench. **F** replays the original tune after you wind the box. In sound-only mode, aiming at a pipe after both clues gives a quiet preview. A mistake wakes the reflection and resets the tune. Find your way back to the cabin when the latch clicks.

**5   The Wedding Floor**  
A bride waited for someone to open a flooded stair gate. Read an invitation at each end of the hall. At each bell, press **E** once, count her wooden knocks and wait for the high chime. Keep facing the bell and tap **E** once per knock. An early reply or walking away brings her to the bell. Leave through the east gate.

**6   Black Rain**  
Flat 1804 made the last emergency call. Check the service phone just inside 1801, then find the three wheels in laundry 1803. Listen for leaking pipes. Press **Q** near the wheels to hear which pipes are wet. Once the stairs are dry, reach the intercom behind 1804. Speak loudly or play the radio nearby at 40% or more. With no microphone, you can also hold **E** on the emergency buzzer for 1.5 seconds. Drop the radio to use the stair door.

## The last message

Open the released door with **E** and walk through. **Enter** takes you to the next unfinished chapter. **R** replays the current one. **Tab** returns to the menu and **Esc** quits. After all four escapes, stay on the ending screen to hear the last call.

Capture returns you to the starting point with your evidence and released locks intact. Leaving a chapter restarts its puzzles. The game remembers completed chapters on this computer. You can play them in any order.

**3** opens Settings. Turn Monster off to solve the puzzles without capture. The story is designed for solo play. **4** opens the existing co-op mode, where props, puzzle state and chapter completion are local to each player.

## Audio and project

The dispatches use offline Windows speech synthesis. The four radio broadcasts, echo controls and floor plans remain in place. Recording credits and licenses are in AUDIO-CREDITS.txt. The face meshes use the CC0 MakeHuman base topology.

The Unity source includes the finished assets. Open it with Unity 6000.6.12f1 and build with BuildEcho.Build. To run the local story tests with microphone input disabled, use EchoRoom.exe -batchmode -force-d3d11 -house -selftest story -logFile house.log. Substitute -meadow, -wedding or -rain to test the other chapters. These tests use staged positions, interaction raycasts and simulated inputs. They leave saved progress alone.

Optional audio rebuilds use Tools/LineVoices.ps1 with a destination folder, then Tools/FourthLine.py with that folder and the three original recordings listed in its header. Use Python with NumPy, SciPy and soundfile. The game itself needs none of these tools.
