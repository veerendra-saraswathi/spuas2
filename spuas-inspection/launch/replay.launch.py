"""ros2 launch /absolute/path/to/replay.launch.py bag:=/absolute/path/to/bag"""
from launch import LaunchDescription
from launch.actions import DeclareLaunchArgument, ExecuteProcess
from launch.substitutions import LaunchConfiguration


def generate_launch_description():
    return LaunchDescription([
        DeclareLaunchArgument("bag", description="Inspection image bag directory"),
        ExecuteProcess(cmd=["ros2", "bag", "play", LaunchConfiguration("bag"), "--clock"],
                       output="screen"),
    ])
