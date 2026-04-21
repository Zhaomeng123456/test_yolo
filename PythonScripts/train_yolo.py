# -*- coding: utf-8 -*-
import argparse
import os
import sys


def main() -> int:
    parser = argparse.ArgumentParser(description="Train YOLO object detection model")
    parser.add_argument("--data", required=True)
    parser.add_argument("--model", required=True)
    parser.add_argument("--epochs", type=int, default=50)
    parser.add_argument("--imgsz", type=int, default=640)
    parser.add_argument("--batch", type=int, default=8)
    parser.add_argument("--device", default="cpu")
    parser.add_argument("--project", required=True)
    parser.add_argument("--name", default="object_train")
    args = parser.parse_args()

    try:
        from ultralytics import YOLO
    except Exception as exc:
        print(f"ERROR|failed to import ultralytics: {exc}")
        return 1

    print("INFO|start training")
    print(f"INFO|data={args.data}")
    print(f"INFO|model={args.model}")

    model = YOLO(args.model)
    model.train(
        data=args.data,
        epochs=args.epochs,
        imgsz=args.imgsz,
        batch=args.batch,
        device=args.device,
        project=args.project,
        name=args.name,
        exist_ok=True,
    )

    save_dir = os.path.join(args.project, args.name)
    best_model = os.path.join(save_dir, "weights", "best.pt")
    last_model = os.path.join(save_dir, "weights", "last.pt")
    print(f"TRAIN_OUTPUT|{save_dir}")
    if os.path.exists(best_model):
        print(f"BEST_MODEL|{best_model}")
    if os.path.exists(last_model):
        print(f"LAST_MODEL|{last_model}")
    print("INFO|training completed")
    return 0


if __name__ == "__main__":
    sys.exit(main())
