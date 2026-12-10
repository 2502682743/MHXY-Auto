import { reactive } from 'vue';

const state = reactive({
  devices: [],
  selectedDevice: null,
  isConnected: false
});

const mutations = {
  setDevices(devices) {
    state.devices = devices;
  },
  setSelectedDevice(device) {
    state.selectedDevice = device;
  },
  setConnected(connected) {
    state.isConnected = connected;
  },
  updateDeviceStatus(deviceId, status) {
    const device = state.devices.find(d => d.client?.id === deviceId);
    if (device) {
      Object.assign(device, status);
    }
  }
};

export default {
  state,
  mutations
};
