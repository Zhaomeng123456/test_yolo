# -*- coding: utf-8 -*-
import argparse
import os
import sys


def main() -> int:
    parser = argparse.ArgumentParser(description="Detect labeled objects using YOLO")
    parser.add_argument("--model", required=True)
    parser.add_argument("--source", required=True)
    parser.add_argument("--conf", type=float, default=0.25)
    parser.add_argument("--project", required=True)
    parser.add_argument("--name", default="detect_result")
    args = parser.parse_args()

    try:
        from ultralytics import YOLO
    except Exception as exc:
        print(f"ERROR|failed to import ultralytics: {exc}")
        return 1

    print("INFO|start detection")
    model = YOLO(args.model)
    results = model.predict(
        source=args.source,
        conf=args.conf,
        save=True,
        project=args.project,
        name=args.name,
        exist_ok=True,
    )

    output_dir = os.path.join(args.project, args.name)
    print(f"OUTPUT_DIR|{output_dir}")

    for result in results:
        image_path = getattr(result, "path", args.source)
        names = getattr(result, "names", {})
        boxes = getattr(result, "boxes", None)
        if boxes is None:
            continue

        xyxy_list = boxes.xyxy.tolist()
        conf_list = boxes.conf.tolist()
        cls_list = boxes.cls.tolist()

        for xyxy, conf, cls_id in zip(xyxy_list, conf_list, cls_list):
            label = names.get(int(cls_id), str(int(cls_id))) if isinstance(names, dict) else str(int(cls_id))
            print(
                "DETECTION|{0}|{1}|{2:.4f}|{3:.2f}|{4:.2f}|{5:.2f}|{6:.2f}".format(
                    image_path,
                    label,
                    conf,
                    xyxy[0],
                    xyxy[1],
                    xyxy[2],
                    xyxy[3],
                )
            )

    print("INFO|detection completed")
    return 0


if __name__ == "__main__":
    sys.exit(main())
