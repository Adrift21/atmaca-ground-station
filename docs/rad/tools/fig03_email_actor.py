"""Figure 3 (RAD 2.0): adds the external system "E-mail Server" for the password reset by e-mail (UC-15, 15.2).

The actor is a copy of the "Blackbox Decoder" actor of the same diagram, placed at the height of UC-15 and connected to
it with an association like the other ones (2 px, #2E2E2E).

    python fig03_email_actor.py <figure 3 of RAD 1.0> <out.png>
"""
import sys

from PIL import Image, ImageDraw

from retext import replace_text

LINE = (46, 46, 46)
ARM_Y = 659            # height of the arms of the Blackbox Decoder actor (association end)
UC15_RIGHT = (1047, 209)  # right end of the UC-15 ellipse
ACTOR_LEFT_X = 2443    # left end of the actor's association line

source, target = sys.argv[1], sys.argv[2]
image = Image.open(source).convert("RGB")

# Copy of the actor with its stereotype and name, without the end of its association and the label next to it
block = image.crop((2378, 505, 2650, 840))
draw_block = ImageDraw.Draw(block)
draw_block.rectangle((0, 655 - 505, 2446 - 2378, 665 - 505), fill=(255, 255, 255))
draw_block.rectangle((0, 795 - 505, 2396 - 2378, 840 - 505), fill=(255, 255, 255))

dy = UC15_RIGHT[1] - ARM_Y
image.paste(block, (2378, 505 + dy))

# Name of the new actor (two centred lines as in "Blackbox / Decoder")
replace_text(image, (2400, 750 + dy, 2630, 792 + dy), "Blackbox", "E-mail", center=True)
replace_text(image, (2400, 793 + dy, 2630, 835 + dy), "Decoder", "Server", center=True)

# Association UC-15 – E-mail Server
draw = ImageDraw.Draw(image)
draw.line((UC15_RIGHT[0], UC15_RIGHT[1], ACTOR_LEFT_X, UC15_RIGHT[1]), fill=LINE, width=2)

image.save(target, optimize=True)
print(f"{target}: E-mail Server added")
