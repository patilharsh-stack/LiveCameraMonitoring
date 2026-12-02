
from ultralytics import YOLO
import cv2
import sys
import os
import time

# Load YOLO model
model = YOLO(r"C:\AI_Project\yolo11n.pt")

# Receive arguments from C#
rtsp_url = sys.argv[1]
output_path = sys.argv[2]

# Temporary image path
temp_path = output_path + ".tmp.jpg"

# Connect to DVR
cap = cv2.VideoCapture(rtsp_url)

if not cap.isOpened():
    print("Camera connection failed!")
    sys.exit(1)

print("YOLO AI Detection Started!")

try:
    while True:

        ret, frame = cap.read()

        if not ret:
            print("Frame not received!")
            time.sleep(0.1)
            continue

        # Detect Person, Car, Motorcycle
        results = model.predict(
            source=frame,
            classes=[0, 2, 3],
            conf=0.5,
            verbose=False
        )

        # Draw bounding boxes
        output_frame = results[0].plot()

        # Save AI image
        if cv2.imwrite(temp_path, output_frame):
            os.replace(temp_path, output_path)

finally:
    cap.release()

    if os.path.exists(temp_path):
        os.remove(temp_path)

    print("YOLO AI Detection Stopped!")
