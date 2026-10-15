"""Derive Lexnip's compact CTC outputs from the pinned upstream ONNX export.

Development tool only (onnx 1.23.2); never runs during build or activation.
Usage: python scripts/prepare-ocr-recognizer.py <upstream-inference.onnx> <output.onnx>
"""
import hashlib
import sys
from pathlib import Path

import onnx
from onnx import TensorProto, helper

SOURCE_SHA256 = "9ef676d6ed3c88256a2d92c640c44f25b0c40947e111b14b8be8f594091563e6"


def prepare(source: Path, destination: Path) -> None:
    data = source.read_bytes()
    if hashlib.sha256(data).hexdigest() != SOURCE_SHA256:
        raise ValueError("Expected the pinned, unmodified PP-OCRv6 tiny recognizer")
    model = onnx.load_model_from_string(data)
    output = model.graph.output[0]
    dimensions = output.type.tensor_type.shape.dim
    shape = [dim.dim_param or dim.dim_value for dim in dimensions[:2]]
    # Opset 11 ArgMax selects the first maximum, matching the original greedy
    # decoder's strict '>' comparison. Softmax, weights and timesteps stay intact.
    model.graph.node.extend([
        helper.make_node("ArgMax", [output.name], ["ctc_indices"], axis=2, keepdims=0),
        helper.make_node("ReduceMax", [output.name], ["ctc_probs"], axes=[2], keepdims=0),
    ])
    del model.graph.output[:]
    model.graph.output.extend([
        helper.make_tensor_value_info("ctc_indices", TensorProto.INT64, shape),
        helper.make_tensor_value_info("ctc_probs", TensorProto.FLOAT, shape),
    ])
    onnx.checker.check_model(model)
    onnx.save_model(model, destination)
    print(hashlib.sha256(destination.read_bytes()).hexdigest())


if __name__ == "__main__":
    prepare(Path(sys.argv[1]), Path(sys.argv[2]))
